# How this app was made

An agent wrote this app from the prompt below: Claude Opus 5.6, in Claude Code, on 22 December 2026. Copy the prompt to your own agent, change what you like, and let it build and deploy your version.

## Prompt

```text
Build a meeting room booking app with ASP.NET Core on .NET 10 and PostgreSQL, ready to deploy on SmallRun. First read https://www.smallrun.app/AGENTS.md and follow its rules.

- The home page shows one day: each room with its bookings, and links to the day before and after. Anyone can see when a room is taken, but only a signed-in person sees who booked it and the title.
- A signed-in person can book a room for a title, a day, a start and an end, in steps of 15 minutes, for at most 4 hours and at most 60 days ahead. They can cancel their own bookings. All times are UTC, and the pages say so.
- Two bookings of a room can never overlap, even if two people book at once: let PostgreSQL enforce it.
- The app starts with three rooms: Oak, Pine and Birch. The person whose user id is in the ADMIN_USER_ID environment variable can add and remove rooms. The app works when that variable is not set.
- A visitor who has not signed in sees a sign-in link in place of the form.
- Use minimal APIs or Razor Pages, and Npgsql without Entity Framework. The app makes its tables at startup and reads DATABASE_URL. Render the pages on the server, with no JavaScript framework and no CDN. Make it look clean on a phone and in dark mode.
- Protect the forms against cross-site requests, and check every input and every permission on the server.
- Add a health check at /healthz and tests of the booking rules.
- Write a short README.md: what the app does, how to run it and its tests locally with a PostgreSQL in Docker, and how to try it as a signed-in person with curl.

The app and its database share 256 MB of memory and a quarter of a core, so keep both small. Keep the code small and easy to read. Run the tests before you finish. Do not deploy it.
```

## What was added to the prompt

The agent was also told to work in an empty folder, to write in English, to do no more than the prompt says, and to leave no build output behind. It was told to keep one project file in the root and the tests in a subfolder, and to measure the app's memory in a container of 128 MB.

Not written by the agent: this file, `LICENSE`, `AGENTS.md` (a copy of https://www.smallrun.app/AGENTS.md), and in `README.md` the button and the section "Deploy your own copy". The code is as the agent left it.
