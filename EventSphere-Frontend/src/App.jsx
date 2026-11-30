
import { useEffect, useMemo, useState } from "react";
import "./App.css";

const API = "http://localhost:5187/api";

function decodeJwt(token) {
  try {
    const part = token.split(".")[1].replace(/-/g, "+").replace(/_/g, "/");
    return JSON.parse(decodeURIComponent(
      atob(part.padEnd(part.length + (4 - part.length % 4) % 4, "="))
        .split("")
        .map(c => "%" + c.charCodeAt(0).toString(16).padStart(2, "0"))
        .join("")
    ));
  } catch {
    return {};
  }
}

function getRoles(token) {
  const payload = decodeJwt(token);
  const values = [];

  for (const [key, value] of Object.entries(payload)) {
    const lower = key.toLowerCase();

    if (
      lower === "role" ||
      lower === "roles" ||
      lower.endsWith("/role") ||
      lower.includes("claims/role")
    ) {
      if (Array.isArray(value)) values.push(...value);
      else if (value != null) values.push(value);
    }
  }

  return [...new Set(values.flatMap(value =>
    String(value).split(/[,\s]+/).map(x => x.trim()).filter(Boolean)
  ))];
}

function getPrimaryRole(token) {
  const payload = decodeJwt(token);
  const roles = getRoles(token);

  const allRoleText = Object.entries(payload)
    .filter(([key]) => {
      const lower = key.toLowerCase();

      return (
        lower === "role" ||
        lower === "roles" ||
        lower.endsWith("/role") ||
        lower.includes("claims/role")
      );
    })
    .map(([, value]) => Array.isArray(value) ? value.join(" ") : String(value))
    .join(" ");

  if (roles.includes("SuperAdmin") || allRoleText.includes("SuperAdmin"))
    return "SuperAdmin";

  if (roles.includes("EventOrganiser") || allRoleText.includes("EventOrganiser"))
    return "EventOrganiser";

  if (roles.includes("Participant") || allRoleText.includes("Participant"))
    return "Participant";

  return "Unknown";
}

async function readResponse(response) {
  const text = await response.text();
  let data = {};

  if (text) {
    try {
      data = JSON.parse(text);
    } catch {
      data = { message: text };
    }
  }

  if (!response.ok) {
    throw new Error(
      data.message ||
      data.title ||
      data.error ||
      (data.errors ? JSON.stringify(data.errors) : `Request failed (${response.status})`)
    );
  }

  return data;
}

function App() {
  const [token, setToken] = useState(() => localStorage.getItem("token") || "");
  const [role, setRole] = useState(() => getPrimaryRole(localStorage.getItem("token") || ""));

  const [userName, setUserName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [fullName, setFullName] = useState("");
  const [isRegister, setIsRegister] = useState(false);

  const [page, setPage] = useState("dashboard");

  const [events, setEvents] = useState([]);
  const [bookings, setBookings] = useState([]);
  const [notifications, setNotifications] = useState([]);
  const [reports, setReports] = useState(null);

  // Attendance states
  const [attendanceEventId, setAttendanceEventId] = useState("");
  const [attendanceParticipants, setAttendanceParticipants] = useState([]);
  const [attendanceReport, setAttendanceReport] = useState(null);
  const [attendanceLoading, setAttendanceLoading] = useState(false);

  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");

  const [assignEmail, setAssignEmail] = useState("");
  const [assignRole, setAssignRole] = useState("EventOrganiser");

  const [eventForm, setEventForm] = useState({
    title: "",
    description: "",
    category: "Other",
    location: "",
    eventDate: "",
    capacity: 50
  });

  const [editingEventId, setEditingEventId] = useState(null);

  const headers = useMemo(() => ({
    "Content-Type": "application/json",
    Authorization: `Bearer ${token}`
  }), [token]);

  const isAdmin = role === "SuperAdmin";
  const isOrganiser = role === "EventOrganiser";
  const isParticipant = role === "Participant";

  // API HELPER
  async function api(path, options = {}, authToken = token) {
    const response = await fetch(`${API}${path}`, {
      ...options,
      headers: {
        ...(options.body ? { "Content-Type": "application/json" } : {}),
        ...(authToken ? { Authorization: `Bearer ${authToken}` } : {}),
        ...(options.headers || {})
      }
    });

    return readResponse(response);
  }

  // LOAD APPLICATION DATA
  async function loadData(authToken = token, currentRole = getPrimaryRole(authToken)) {
    if (!authToken) return;

    setError("");

    try {
      const eventPath = ["SuperAdmin", "EventOrganiser"].includes(currentRole)
        ? "/Event/my-events"
        : "/Event";

      const eventRequest = fetch(`${API}${eventPath}`, {
        headers: { Authorization: `Bearer ${authToken}` }
      });

      const bookingRequest = currentRole === "Participant"
        ? fetch(`${API}/Booking/my-bookings`, {
            headers: { Authorization: `Bearer ${authToken}` }
          })
        : Promise.resolve(null);

      const notificationRequest = currentRole === "Participant"
        ? fetch(`${API}/Notification`, {
            headers: { Authorization: `Bearer ${authToken}` }
          })
        : Promise.resolve(null);

      const reportRequest = ["SuperAdmin", "EventOrganiser"].includes(currentRole)
        ? fetch(`${API}/Reports/dashboard`, {
            headers: { Authorization: `Bearer ${authToken}` }
          })
        : Promise.resolve(null);

      const [
        eventRes,
        bookingRes,
        notificationRes,
        reportRes
      ] = await Promise.all([
        eventRequest,
        bookingRequest,
        notificationRequest,
        reportRequest
      ]);

      if (eventRes.ok) {
        const data = await eventRes.json();
        setEvents(Array.isArray(data) ? data : (data.value || []));
      } else if (eventRes.status === 401) {
        throw new Error("Session expired. Please login again.");
      } else {
        const errorData = await eventRes.json().catch(() => ({}));
        throw new Error(errorData.message || `Events request failed (${eventRes.status})`);
      }

      if (bookingRes?.ok) {
        const data = await bookingRes.json();
        setBookings(Array.isArray(data) ? data : (data.value || []));
      }

      if (notificationRes?.ok) {
        const data = await notificationRes.json();
        setNotifications(Array.isArray(data) ? data : (data.value || []));
      }

      if (reportRes?.ok) {
        setReports(await reportRes.json());
      } else if (reportRes && reportRes.status === 403) {
        setReports(null);
      }

    } catch (err) {
      setError(err.message || "Could not connect to the backend.");
    }
  }

  // RESTORE SESSION
  useEffect(() => {
    if (token) {
      const detectedRole = getPrimaryRole(token);
      setRole(detectedRole);

      const payload = decodeJwt(token);
      setUserName(payload.unique_name || payload.name || "User");

      loadData(token, detectedRole);
    }

    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // LOGIN
  async function login(e) {
    e.preventDefault();

    setBusy(true);
    setError("");

    try {
      const data = await api("/Auth/login", {
        method: "POST",
        body: JSON.stringify({ email, password })
      }, "");

      if (!data.token) {
        throw new Error("Login response did not contain a token.");
      }

      localStorage.setItem("token", data.token);

      const detectedRole = getPrimaryRole(data.token);

      setToken(data.token);
      setRole(detectedRole);
      setUserName(email.split("@")[0]);
      setPage("dashboard");

      await loadData(data.token, detectedRole);

    } catch (err) {
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  // REGISTER
  async function register(e) {
    e.preventDefault();

    setBusy(true);
    setError("");

    try {
      await api("/Auth/register", {
        method: "POST",
        body: JSON.stringify({ fullName, email, password })
      }, "");

      setSuccess("Registration successful. Please sign in.");
      setIsRegister(false);
      setFullName("");
      setPassword("");

    } catch (err) {
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  // LOGOUT
  function logout() {
    localStorage.removeItem("token");

    setToken("");
    setRole("Unknown");
    setUserName("");
    setEvents([]);
    setBookings([]);
    setNotifications([]);
    setReports(null);
    setAttendanceParticipants([]);
    setAttendanceReport(null);
    setAttendanceEventId("");
    setPage("dashboard");
    setPassword("");
  }

  // BOOK EVENT
  async function bookEvent(eventId) {
    try {
      const data = await api("/Booking", {
        method: "POST",
        body: JSON.stringify({ eventId })
      });

      setSuccess(data.message || "Booking request completed.");
      await loadData();

    } catch (err) {
      setError(err.message);
    }
  }

  // CANCEL BOOKING
  async function cancelBooking(id) {
    if (!window.confirm("Are you sure you want to cancel this booking?"))
      return;

    try {
      const data = await api(`/Booking/${id}/cancel`, {
        method: "PUT"
      });

      setSuccess(data.message || "Booking cancelled.");
      await loadData();

    } catch (err) {
      setError(err.message);
    }
  }

  // MARK NOTIFICATION AS READ
  async function markAsRead(id) {
    try {
      await api(`/Notification/${id}/read`, {
        method: "PUT"
      });

      setSuccess("Notification marked as read.");
      await loadData();

    } catch (err) {
      setError(err.message);
    }
  }

  // ASSIGN USER ROLE
  async function assignUserRole(e) {
    e.preventDefault();

    try {
      const query =
        `email=${encodeURIComponent(assignEmail)}&role=${encodeURIComponent(assignRole)}`;

      const data = await api(`/Admin/assign-role?${query}`, {
        method: "POST"
      });

      setSuccess(data.message || "Role assignment completed.");
      setAssignEmail("");

    } catch (err) {
      setError(err.message);
    }
  }

  // UPDATE EVENT FORM
  function updateEventField(e) {
    const { name, value } = e.target;

    setEventForm(old => ({
      ...old,
      [name]: name === "capacity" ? Number(value) : value
    }));
  }

  // EDIT EVENT
  function startEdit(event) {
    setEditingEventId(event.id);

    setEventForm({
      title: event.title || "",
      description: event.description || "",
      category: event.category || "Other",
      location: event.location || "",
      eventDate: event.eventDate
        ? new Date(event.eventDate).toISOString().slice(0, 16)
        : "",
      capacity: event.capacity || 1
    });

    setPage("eventForm");
  }

  // RESET EVENT FORM
  function resetEventForm() {
    setEditingEventId(null);

    setEventForm({
      title: "",
      description: "",
      category: "Other",
      location: "",
      eventDate: "",
      capacity: 50
    });
  }

  // CREATE / UPDATE EVENT
  async function saveEvent(e) {
    e.preventDefault();

    const body = {
      ...eventForm,
      eventDate: new Date(eventForm.eventDate).toISOString(),
      capacity: Number(eventForm.capacity)
    };

    try {
      const path = editingEventId
        ? `/Event/${editingEventId}`
        : "/Event";

      await api(path, {
        method: editingEventId ? "PUT" : "POST",
        body: JSON.stringify(body)
      });

      setSuccess(editingEventId ? "Event updated." : "Event created.");

      resetEventForm();
      setPage("events");

      await loadData();

    } catch (err) {
      setError(err.message);
    }
  }

  // PUBLISH EVENT
  async function publishEvent(id) {
    try {
      await api(`/Event/${id}/publish`, {
        method: "PUT"
      });

      setSuccess("Event published successfully.");
      await loadData();

    } catch (err) {
      setError(err.message);
    }
  }

  // DELETE EVENT
  async function deleteEvent(id) {
    if (!window.confirm("Delete this event? Events with bookings may not be deletable."))
      return;

    try {
      await api(`/Event/${id}`, {
        method: "DELETE"
      });

      setSuccess("Event deleted successfully.");
      await loadData();

    } catch (err) {
      setError(err.message);
    }
  }

  // LOAD ATTENDANCE PARTICIPANTS AND REPORT
  async function loadAttendance(eventId = attendanceEventId) {
    if (!eventId) {
      setError("Please select an event first.");
      return;
    }

    setAttendanceLoading(true);
    setError("");

    try {
      const [participantsData, reportData] = await Promise.all([
        api(`/Attendance/events/${eventId}/participants`),
        api(`/Attendance/events/${eventId}/report`)
      ]);

      setAttendanceParticipants(participantsData.participants || []);
      setAttendanceReport(reportData);
      setAttendanceEventId(String(eventId));

    } catch (err) {
      setError(err.message || "Could not load attendance.");
      setAttendanceParticipants([]);
      setAttendanceReport(null);

    } finally {
      setAttendanceLoading(false);
    }
  }

  // MARK PRESENT OR ABSENT
  async function markAttendance(bookingId, isAttended) {
    if (!attendanceEventId) return;

    try {
      const data = await api(
        `/Attendance/events/${attendanceEventId}/bookings/${bookingId}`,
        {
          method: "PUT",
          body: JSON.stringify({ isAttended })
        }
      );

      setSuccess(data.message || "Attendance updated successfully.");
      await loadAttendance(attendanceEventId);

    } catch (err) {
      setError(err.message || "Could not update attendance.");
    }
  }

  // SIDEBAR MENU
  const menuItems = isAdmin
    ? [
        ["dashboard", "Admin Dashboard"],
        ["manageRoles", "Manage User Roles"],
        ["events", "Manage Events"],
        ["attendance", "Attendance"],
        ["reports", "Reports"]
      ]
    : isOrganiser
      ? [
          ["dashboard", "Organiser Dashboard"],
          ["events", "My Events"],
          ["eventForm", "Create Event"],
          ["attendance", "Attendance"],
          ["reports", "Reports"]
        ]
      : [
          ["dashboard", "Dashboard"],
          ["events", "Explore Events"],
          ["bookings", "My Bookings"],
          ["notifications", "Notifications"]
        ];

  const title = {
    dashboard: isAdmin
      ? "Admin Dashboard"
      : isOrganiser
        ? "Organiser Dashboard"
        : "Dashboard",

    manageRoles: "Manage User Roles",
    events: isAdmin ? "Manage Events" : isOrganiser ? "My Events" : "Explore Events",
    eventForm: editingEventId ? "Edit Event" : "Create Event",
    attendance: "Attendance Management",
    reports: "Reports",
    bookings: "My Bookings",
    notifications: "Notifications"
  }[page] || "EventSphere";

  // LOGIN PAGE
  if (!token) {
    return (
      <div className="login-page">
        <form
          className="login-card"
          onSubmit={isRegister ? register : login}
        >
          <div className="brand-icon">E</div>
          <h1>EventSphere</h1>
          <p>Discover events. Make memories.</p>

          {isRegister && (
            <>
              <label>Full Name</label>
              <input
                value={fullName}
                onChange={e => setFullName(e.target.value)}
                required
                placeholder="Your full name"
              />
            </>
          )}

          <label>Email address</label>
          <input
            type="email"
            value={email}
            onChange={e => setEmail(e.target.value)}
            required
            placeholder="you@example.com"
          />

          <label>Password</label>
          <input
            type="password"
            value={password}
            onChange={e => setPassword(e.target.value)}
            required
            minLength={8}
            placeholder="Password"
          />

          {error && <p className="alert error">{error}</p>}
          {success && <p className="alert success">{success}</p>}

          <button className="primary-btn" disabled={busy}>
            {busy
              ? "Please wait..."
              : isRegister
                ? "Create Account"
                : "Sign In"}
          </button>

          <p className="auth-switch">
            {isRegister ? "Already registered?" : "New to EventSphere?"}

            <button
              type="button"
              className="link-btn"
              onClick={() => {
                setIsRegister(!isRegister);
                setError("");
                setSuccess("");
              }}
            >
              {isRegister ? "Sign In" : "Register"}
            </button>
          </p>

          <small>Event Management System</small>
        </form>
      </div>
    );
  }

  // MAIN APPLICATION
  return (
    <div className="app-layout">
      <aside className="sidebar">
        <h2>
          <span className="brand-icon-small">E</span> EventSphere
        </h2>

        <p className="menu-label">MENU</p>

        <nav>
          {menuItems.map(([key, label]) => (
            <button
              key={key}
              className={`nav-item ${page === key ? "active" : ""}`}
              onClick={() => {
                setPage(key);
                setError("");
                setSuccess("");

                if (key !== "eventForm") {
                  loadData();
                }
              }}
            >
              {label}
            </button>
          ))}
        </nav>

        <button className="logout-btn" onClick={logout}>
          Logout
        </button>
      </aside>

      <main className="main-content">
        <header className="page-header">
          <div>
            <h1>{title}</h1>
            <p>Welcome back, {userName || "User"}!</p>
            <small className="role-label">Role: {role}</small>
          </div>

          <button
            className="secondary-btn"
            onClick={() => page === "attendance" ? loadAttendance() : loadData()}
          >
            Refresh Data
          </button>
        </header>

        {error && (
          <div className="alert error">
            {error}
            <button onClick={() => setError("")}>×</button>
          </div>
        )}

        {success && (
          <div className="alert success">
            {success}
            <button onClick={() => setSuccess("")}>×</button>
          </div>
        )}

        {/* ADMIN DASHBOARD */}
        {page === "dashboard" && isAdmin && (
          <>
            <div className="stats-grid">
              <Stat label="Total Events" value={reports?.totalEvents ?? events.length} />
              <Stat label="Total Bookings" value={reports?.totalBookings ?? "—"} />
              <Stat label="Published Events" value={reports?.publishedEvents ?? "—"} />
            </div>

            <section className="content-card">
              <h2>Super Admin Panel</h2>
              <p>Manage user roles, events and system reports.</p>
              <button
                className="primary-btn compact"
                onClick={() => setPage("manageRoles")}
              >
                Manage User Roles
              </button>
            </section>
          </>
        )}

        {/* ORGANISER DASHBOARD */}
        {page === "dashboard" && isOrganiser && (
          <>
            <div className="stats-grid">
              <Stat label="My Events" value={events.length} />
              <Stat label="Total Bookings" value={reports?.totalBookings ?? "—"} />
              <Stat label="Published Events" value={reports?.publishedEvents ?? "—"} />
            </div>

            <section className="content-card">
              <h2>Event Organiser Workspace</h2>
              <p>Create and manage events assigned to your account.</p>
              <button
                className="primary-btn compact"
                onClick={() => {
                  resetEventForm();
                  setPage("eventForm");
                }}
              >
                Create Event
              </button>
            </section>
          </>
        )}

        {/* PARTICIPANT DASHBOARD */}
        {page === "dashboard" && isParticipant && (
          <>
            <div className="stats-grid">
              <Stat label="Total Events" value={events.length} />
              <Stat label="My Bookings" value={bookings.length} />
              <Stat label="Notifications" value={notifications.length} />
            </div>

            <section className="content-card">
              <h2>Upcoming Events</h2>
              <EventGrid
                events={events.slice(0, 3)}
                onBook={bookEvent}
                participant
              />
            </section>
          </>
        )}

        {/* MANAGE USER ROLES */}
        {page === "manageRoles" && isAdmin && (
          <section className="content-card form-card">
            <h2>Assign User Role</h2>
            <p>Enter the email of an existing account and select its role.</p>

            <form onSubmit={assignUserRole}>
              <label>User Email</label>
              <input
                type="email"
                value={assignEmail}
                onChange={e => setAssignEmail(e.target.value)}
                required
                placeholder="user@example.com"
              />

              <label>Select Role</label>
              <select
                value={assignRole}
                onChange={e => setAssignRole(e.target.value)}
              >
                <option value="Participant">Participant</option>
                <option value="EventOrganiser">Event Organiser</option>
                <option value="SuperAdmin">Super Admin</option>
              </select>

              <button className="primary-btn" type="submit">
                Assign Role
              </button>
            </form>

            <p className="hint">
              If the account already has this role, the backend may report that it is already assigned.
            </p>
          </section>
        )}

        {/* CREATE / EDIT EVENT */}
        {page === "eventForm" && (isAdmin || isOrganiser) && (
          <section className="content-card form-card">
            <h2>{editingEventId ? "Update Event" : "Create New Event"}</h2>

            <form onSubmit={saveEvent}>
              <label>Event Title</label>
              <input
                name="title"
                value={eventForm.title}
                onChange={updateEventField}
                required
                maxLength={150}
              />

              <label>Description</label>
              <textarea
                name="description"
                value={eventForm.description}
                onChange={updateEventField}
                required
                rows={4}
              />

              <label>Category</label>
              <select name="category" value={eventForm.category} onChange={updateEventField} required>
                <option>Other</option>
                <option>Technology</option>
                <option>Business</option>
                <option>Education</option>
                <option>Music</option>
                <option>Sports</option>
                <option>Arts & Culture</option>
                <option>Community</option>
              </select>

              <label>Location</label>
              <input
                name="location"
                value={eventForm.location}
                onChange={updateEventField}
                required
              />

              <label>Event Date and Time</label>
              <input
                type="datetime-local"
                name="eventDate"
                value={eventForm.eventDate}
                onChange={updateEventField}
                required
              />

              <label>Capacity</label>
              <input
                type="number"
                name="capacity"
                min="1"
                max="100000"
                value={eventForm.capacity}
                onChange={updateEventField}
                required
              />

              <div className="button-row">
                <button className="primary-btn" type="submit">
                  {editingEventId ? "Save Changes" : "Create Event"}
                </button>

                <button
                  className="secondary-btn"
                  type="button"
                  onClick={() => {
                    resetEventForm();
                    setPage("events");
                  }}
                >
                  Cancel
                </button>
              </div>
            </form>
          </section>
        )}

        {/* EVENTS / MY EVENTS */}
        {page === "events" && (
          <section className="content-card">
            <div className="section-heading">
              <h2>
                {isParticipant
                  ? "Available Events"
                  : isOrganiser
                    ? "My Events"
                    : "Manage Events"}
              </h2>

              {(isAdmin || isOrganiser) && (
                <button
                  className="primary-btn compact"
                  onClick={() => {
                    resetEventForm();
                    setPage("eventForm");
                  }}
                >
                  Create Event
                </button>
              )}
            </div>

            <EventGrid
              events={events}
              participant={isParticipant}
              manager={isAdmin || isOrganiser}
              onBook={bookEvent}
              onEdit={startEdit}
              onPublish={publishEvent}
              onDelete={deleteEvent}
            />

            {(isAdmin || isOrganiser) && (
              <p className="hint">
                You can view and manage your events here, including unpublished drafts.
              </p>
            )}
          </section>
        )}

        {/* ATTENDANCE MANAGEMENT */}
        {page === "attendance" && (isAdmin || isOrganiser) && (
          <section className="content-card">
            <div className="section-heading">
              <h2>Attendance Management</h2>
            </div>

            <label>Select Event</label>

            <div className="button-row">
              <select
                value={attendanceEventId}
                onChange={e => {
                  setAttendanceEventId(e.target.value);
                  setAttendanceParticipants([]);
                  setAttendanceReport(null);
                }}
              >
                <option value="">Choose an event</option>

                {events.map(event => (
                  <option key={event.id} value={event.id}>
                    {event.title}
                  </option>
                ))}
              </select>

              <button
                className="primary-btn"
                type="button"
                disabled={!attendanceEventId || attendanceLoading}
                onClick={() => loadAttendance(attendanceEventId)}
              >
                {attendanceLoading ? "Loading..." : "Load Participants"}
              </button>
            </div>

            {attendanceReport && (
              <>
                <h3>{attendanceReport.eventTitle} — Attendance Report</h3>

                <div className="stats-grid">
                  <Stat
                    label="Total Participants"
                    value={attendanceReport.totalParticipants ?? 0}
                  />
                  <Stat
                    label="Present"
                    value={attendanceReport.present ?? 0}
                  />
                  <Stat
                    label="Absent"
                    value={attendanceReport.absent ?? 0}
                  />
                  <Stat
                    label="Not Marked"
                    value={attendanceReport.notMarked ?? 0}
                  />
                  <Stat
                    label="Attendance %"
                    value={`${attendanceReport.attendancePercentage ?? 0}%`}
                  />
                </div>
              </>
            )}

            {attendanceParticipants.length > 0 ? (
              <div className="attendance-list">
                <h3>Confirmed Participants</h3>

                {attendanceParticipants.map(participant => (
                  <div className="booking-row" key={participant.bookingId}>
                    <div>
                      <h3>{participant.participantName || "Unknown Participant"}</h3>
                      <p>{participant.email || "No email available"}</p>
                      <p>
                        Status: <strong>{participant.attendanceStatus}</strong>
                      </p>
                    </div>

                    <div className="button-row">
                      <button
                        className="primary-btn"
                        type="button"
                        onClick={() => markAttendance(participant.bookingId, true)}
                      >
                        Present
                      </button>

                      <button
                        className="danger-btn"
                        type="button"
                        onClick={() => markAttendance(participant.bookingId, false)}
                      >
                        Absent
                      </button>
                    </div>
                  </div>
                ))}
              </div>
            ) : attendanceReport ? (
              <p>No confirmed participants found for this event.</p>
            ) : (
              <p>Select an event and click Load Participants to manage attendance.</p>
            )}
          </section>
        )}

        {/* REPORTS */}
        {page === "reports" && (isAdmin || isOrganiser) && (
          <section className="content-card">
            <h2>Dashboard Reports</h2>

            {reports ? (
              <div className="stats-grid">
                <Stat label="Total Events" value={reports.totalEvents ?? 0} />
                <Stat label="Published Events" value={reports.publishedEvents ?? 0} />
                <Stat label="Total Bookings" value={reports.totalBookings ?? 0} />
                <Stat label="Confirmed" value={reports.confirmedBookings ?? 0} />
                <Stat label="Cancelled" value={reports.cancelledBookings ?? 0} />
                <Stat label="Waitlisted" value={reports.waitlistedBookings ?? 0} />
              </div>
            ) : (
              <p>Reports are unavailable. Check the Reports API permissions and refresh.</p>
            )}
          </section>
        )}

        {/* MY BOOKINGS */}
        {page === "bookings" && isParticipant && (
          <section className="content-card">
            <h2>Booking History</h2>

            {bookings.map(booking => (
              <div className="booking-row" key={booking.id}>
                <div>
                  <h3>{booking.eventTitle || `Event #${booking.eventId}`}</h3>
                  <p>Status: {booking.status}</p>
                </div>

                {booking.status !== "Cancelled" && (
                  <button
                    className="danger-btn"
                    onClick={() => cancelBooking(booking.id)}
                  >
                    Cancel Booking
                  </button>
                )}
              </div>
            ))}

            {!bookings.length && <p>No bookings found.</p>}
          </section>
        )}

        {/* NOTIFICATIONS */}
        {page === "notifications" && isParticipant && (
          <section className="content-card">
            <h2>Your Notifications</h2>

            {notifications.map(notification => (
              <div className="notification-row" key={notification.id}>
                <div>
                  <h3>{notification.title}</h3>
                  <p>{notification.message}</p>
                </div>

                <span className={notification.isRead ? "read-status" : "unread-status"}>
                  {notification.isRead ? "Read" : "Unread"}
                </span>

                {!notification.isRead && (
                  <button
                    className="secondary-btn"
                    onClick={() => markAsRead(notification.id)}
                  >
                    Mark as Read
                  </button>
                )}
              </div>
            ))}

            {!notifications.length && <p>No notifications found.</p>}
          </section>
        )}
      </main>
    </div>
  );
}

// STAT CARD
function Stat({ label, value }) {
  return (
    <div className="stat-card">
      <span>{label}</span>
      <strong>{value}</strong>
    </div>
  );
}

// EVENT GRID
function EventGrid({
  events,
  participant,
  manager,
  onBook,
  onEdit,
  onPublish,
  onDelete
}) {
  if (!events.length) {
    return <p>No events found.</p>;
  }

  return (
    <div className="event-grid">
      {events.map(event => (
        <article className="event-card" key={event.id}>
          <div className="event-banner">EVENT</div>

          <div className="event-meta"><span className="category-chip">{event.category || "Other"}</span></div>
          <h3>{event.title}</h3>
          <p>{event.description}</p>

          <p>
            <strong>Location:</strong> {event.location}
          </p>

          <p>
            <strong>Date:</strong> {new Date(event.eventDate).toLocaleString()}
          </p>

          <p>
            <strong>Available seats:</strong>{" "}
            {Math.max(0, event.capacity - event.bookedSeats)}
          </p>

          {manager && (
            <p>
              <strong>Status:</strong>{" "}
              {event.isPublished ? "Published" : "Draft / Unpublished"}
            </p>
          )}

          {participant && (
            <button
              className="primary-btn"
              onClick={() => onBook(event.id)}
            >
              Book Event
            </button>
          )}

          {manager && (
            <div className="button-row">
              <button
                className="secondary-btn"
                onClick={() => onEdit(event)}
              >
                Edit
              </button>

              {!event.isPublished && (
                <button
                  className="secondary-btn"
                  onClick={() => onPublish(event.id)}
                >
                  Publish
                </button>
              )}

              <button
                className="danger-btn"
                onClick={() => onDelete(event.id)}
              >
                Delete
              </button>
            </div>
          )}
        </article>
      ))}
    </div>
  );
}

export default App;
