# HCL Polaris CAR UI

Angular 20 standalone demo application for a Corrective Action Request workflow.

## Features

- Sign-in and sign-up flows with route guards and client-side JWT-style session validation
- Dashboard with KPI drill-down links into the CAR list
- Searchable CAR list with query-string-backed filters, sorting, and pagination
- Create CAR form restricted to the Car Initiator role
- CAR detail workflow page with status-aware notes, transitions, attachments, and timeline history
- Access denied view for authenticated users without assigned CAR roles

## Demo accounts

All demo accounts use the password shown on the login page: `Password1!`

- `ava@example.com` - Car Initiator
- `owen@example.com` - Car Owner
- `quinn@example.com` - Quality Engineer
- `aria@example.com` - Approver
- `riley@example.com` - No roles, used for the access denied flow

## Development server

```bash
npm start
```

Open `http://localhost:4200/` after the dev server starts.

## Build

```bash
npm run build
```

## Unit tests

```bash
npm test -- --watch=false --browsers=ChromeHeadless
```

## Notes

- The app uses in-memory mock data only; no backend is required.
- JWT handling in this demo is client-side only and intended for UI workflow simulation, not production security.
- Angular CLI 20 is installed, but the current machine's Node 26 runtime may produce support warnings because Angular 20 expects an officially supported Node version.
