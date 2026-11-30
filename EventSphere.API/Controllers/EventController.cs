
using System.Security.Claims;
using EventSphere.API.Data;
using EventSphere.API.DTOs;
using EventSphere.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventSphere.API.Controllers;

[Route("api/[controller]")]
[ApiController]
public class EventController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public EventController(ApplicationDbContext context)
    {
        _context = context;
    }

    private bool TryGetUserId(out int userId)
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out userId);
    }

    private bool CanManageEvent(Event eventItem)
    {
        if (User.IsInRole(RoleConstants.SuperAdmin))
            return true;

        return TryGetUserId(out int userId)
            && eventItem.OrganizerId == userId;
    }

    // CREATE EVENT
    [HttpPost]
    [Authorize(Roles = RoleConstants.SuperAdmin + "," + RoleConstants.EventOrganiser)]
    public async Task<IActionResult> CreateEvent([FromBody] CreateEventDto model)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        if (model.EventDate <= DateTime.UtcNow)
            return BadRequest(new { message = "Event date must be in the future." });

        if (!TryGetUserId(out int userId))
            return Unauthorized();

        var newEvent = new Event
        {
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            Category = model.Category.Trim(),
            Location = model.Location.Trim(),
            EventDate = model.EventDate,
            Capacity = model.Capacity,
            BookedSeats = 0,
            IsPublished = false,
            OrganizerId = userId,
            CreatedAt = DateTime.UtcNow
        };

        _context.Events.Add(newEvent);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetEventById),
            new { id = newEvent.Id },
            new
            {
                message = "Event created successfully.",
                eventId = newEvent.Id,
                newEvent.Title,
                newEvent.Category,
                newEvent.Location,
                newEvent.EventDate,
                newEvent.Capacity,
                newEvent.IsPublished
            });
    }

    // GET MY EVENTS
    // SuperAdmin sees all events.
    // EventOrganiser sees only their own events.
    [HttpGet("my-events")]
    [Authorize(Roles = RoleConstants.SuperAdmin + "," + RoleConstants.EventOrganiser)]
    public async Task<IActionResult> GetMyEvents()
    {
        if (!TryGetUserId(out int userId))
            return Unauthorized();

        var query = _context.Events.AsNoTracking();

        if (!User.IsInRole(RoleConstants.SuperAdmin))
            query = query.Where(e => e.OrganizerId == userId);

        var events = await query
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync();

        return Ok(events);
    }

    // GET ALL PUBLISHED EVENTS
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAllEvents()
    {
        var events = await _context.Events
            .AsNoTracking()
            .Where(e => e.IsPublished && e.EventDate > DateTime.UtcNow)
            .OrderBy(e => e.EventDate)
            .ToListAsync();

        return Ok(events);
    }

    // GET PUBLISHED EVENT BY ID
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetEventById(int id)
    {
        var eventItem = await _context.Events
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.IsPublished);

        if (eventItem == null)
            return NotFound(new { message = "Event not found." });

        return Ok(eventItem);
    }

    // UPDATE EVENT
    [HttpPut("{id:int}")]
    [Authorize(Roles = RoleConstants.SuperAdmin + "," + RoleConstants.EventOrganiser)]
    public async Task<IActionResult> UpdateEvent(
        int id,
        [FromBody] CreateEventDto model)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var eventItem = await _context.Events.FindAsync(id);

        if (eventItem == null)
            return NotFound(new { message = "Event not found." });

        if (!CanManageEvent(eventItem))
            return Forbid();

        if (model.Capacity < eventItem.BookedSeats)
        {
            return BadRequest(new
            {
                message = "Capacity cannot be less than already booked seats."
            });
        }

        if (model.EventDate <= DateTime.UtcNow)
            return BadRequest(new { message = "Event date must be in the future." });

        eventItem.Title = model.Title.Trim();
        eventItem.Description = model.Description.Trim();
        eventItem.Category = model.Category.Trim();
        eventItem.Location = model.Location.Trim();
        eventItem.EventDate = model.EventDate;
        eventItem.Capacity = model.Capacity;

        await _context.SaveChangesAsync();

        return Ok(new { message = "Event updated successfully." });
    }

    // DELETE EVENT
    [HttpDelete("{id:int}")]
    [Authorize(Roles = RoleConstants.SuperAdmin + "," + RoleConstants.EventOrganiser)]
    public async Task<IActionResult> DeleteEvent(int id)
    {
        var eventItem = await _context.Events.FindAsync(id);

        if (eventItem == null)
            return NotFound(new { message = "Event not found." });

        if (!CanManageEvent(eventItem))
            return Forbid();

        var hasBookings = await _context.Bookings
            .AnyAsync(b => b.EventId == id);

        if (hasBookings)
        {
            return Conflict(new
            {
                message = "Event cannot be deleted because bookings exist."
            });
        }

        _context.Events.Remove(eventItem);
        await _context.SaveChangesAsync();

        return Ok(new { message = "Event deleted successfully." });
    }

    // PUBLISH EVENT
    [HttpPut("{id:int}/publish")]
    [Authorize(Roles = RoleConstants.SuperAdmin + "," + RoleConstants.EventOrganiser)]
    public async Task<IActionResult> PublishEvent(int id)
    {
        var eventItem = await _context.Events.FindAsync(id);

        if (eventItem == null)
            return NotFound(new { message = "Event not found." });

        if (!CanManageEvent(eventItem))
            return Forbid();

        if (eventItem.EventDate <= DateTime.UtcNow)
            return BadRequest(new
            {
                message = "Past events cannot be published."
            });

        if (eventItem.IsPublished)
            return BadRequest(new { message = "Event is already published." });

        eventItem.IsPublished = true;
        await _context.SaveChangesAsync();

        return Ok(new { message = "Event published successfully." });
    }

    // UNPUBLISH EVENT
    [HttpPut("{id:int}/unpublish")]
    [Authorize(Roles = RoleConstants.SuperAdmin + "," + RoleConstants.EventOrganiser)]
    public async Task<IActionResult> UnpublishEvent(int id)
    {
        var eventItem = await _context.Events.FindAsync(id);

        if (eventItem == null)
            return NotFound(new { message = "Event not found." });

        if (!CanManageEvent(eventItem))
            return Forbid();

        if (!eventItem.IsPublished)
            return BadRequest(new { message = "Event is already unpublished." });

        eventItem.IsPublished = false;
        await _context.SaveChangesAsync();

        return Ok(new { message = "Event unpublished successfully." });
    }
}
