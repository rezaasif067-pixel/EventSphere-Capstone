
using Microsoft.EntityFrameworkCore;
using EventSphere.API.Data;
using EventSphere.API.Models;

namespace EventSphere.API.Services;

public class EventReminderService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EventReminderService> _logger;

    public EventReminderService(
        IServiceScopeFactory scopeFactory,
        ILogger<EventReminderService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SendEventReminders(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Event reminder service failed.");
            }

            await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
        }
    }

    private async Task SendEventReminders(CancellationToken token)
    {
        using var scope = _scopeFactory.CreateScope();

        var context = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var now = DateTime.UtcNow;
        var reminderStart = now.AddHours(23);
        var reminderEnd = now.AddHours(24);

        var upcomingEvents = await context.Events
            .Where(e => e.IsPublished &&
                        e.EventDate >= reminderStart &&
                        e.EventDate < reminderEnd)
            .ToListAsync(token);

        foreach (var eventItem in upcomingEvents)
        {
            var confirmedBookings = await context.Bookings
                .Where(b => b.EventId == eventItem.Id &&
                            b.Status == "Confirmed")
                .ToListAsync(token);

            foreach (var booking in confirmedBookings)
            {
                var alreadySent = await context.Notifications.AnyAsync(n =>
                    n.UserId == booking.UserId &&
                    n.Type == "EventReminder" &&
                    n.Message.Contains($"Event ID: {eventItem.Id}"),
                    token);

                if (alreadySent)
                    continue;

                context.Notifications.Add(new Notification
                {
                    UserId = booking.UserId,
                    Title = "Upcoming Event Reminder",
                    Message = $"Reminder: {eventItem.Title} is scheduled within 24 hours. Event ID: {eventItem.Id}",
                    Type = "EventReminder"
                });
            }
        }

        await context.SaveChangesAsync(token);
    }
}
