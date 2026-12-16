# CAR Desk client

Angular 20 standalone client for the CAR API. Authentication credentials and the
JWT are held in memory only; signing out or reloading the browser requires a new
sign-in.

## Run locally

1. Start `Car.Web` on `http://localhost:5146` with its local database configured.
2. From this directory run `npm install` once, then `npm start`.
3. Open `http://localhost:4200`. The development proxy forwards `/api` and
   `/auth` requests to the web application.

`npm run build` writes the production client to `src/Car.Web/wwwroot`, which is
served by the ASP.NET Core app. API writes remain subject to server-side
authentication, role, ownership, workflow, and concurrency checks.
