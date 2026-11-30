# EventSphere — Updated Project Handover

This archive is based on the latest `EventSphere-Updated.zip` supplied in the conversation. The existing .NET API, EF Core migrations, and React/Vite application are retained; the frontend has a responsive SaaS visual refresh and now sends/edits the Event Category field.

## Run locally

### Backend
1. Open `EventSphere.API` in a terminal.
2. Confirm SQL Server Express is running and the `DefaultConnection` in `appsettings.json` matches your SQL Server instance.
3. Configure a strong JWT key and bootstrap admin credentials using .NET user-secrets or environment variables. Do not deploy the development JWT key from `appsettings.json`.
4. Run `dotnet restore`.
5. Run `dotnet ef database update`.
6. Run `dotnet run`.
7. Health endpoint: `http://localhost:5187/health`. OpenAPI JSON in Development: `http://localhost:5187/openapi/v1.json`.

### Frontend
1. Open `EventSphere-Frontend` in a separate terminal.
2. Run `npm install`.
3. Run `npm run dev`.
4. Open the Vite URL shown in the terminal (normally `http://localhost:5173`).

## Important integration notes
- The React app currently calls the API at `http://localhost:5187/api`. Update `API` in `src/App.jsx` if your backend uses another port.
- The event form now includes Category, matching `CreateEventDto` and `Event`.
- Password reset token is returned only in Development because no email delivery provider is configured. A production reset flow still requires a real email provider and verified callback URL.
- Swagger UI is not installed in this project; ASP.NET Core OpenAPI JSON is available at `/openapi/v1.json` in Development.
- Test-only `TestController` and `RoleTestController` endpoints have been removed from this handover.

## Current scope and production-readiness caveats
This is a development handover, not a claim of production certification. Before deployment, configure secrets outside source control, HTTPS and trusted origins, email verification/password-reset delivery, structured logging/monitoring, rate limiting, automated tests, backup/restore, and concurrency-safe booking capacity enforcement. Review business rules and run integration tests against your actual SQL Server database.

## Existing database
The archive retains the migrations supplied in the latest ZIP, including `AddAttendanceFields` and `AddEventCategory`. Do not create duplicate migrations for those changes. Run `dotnet ef migrations list` and `dotnet ef database update` against your configured database.
