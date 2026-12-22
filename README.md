# Room booking

[![Deploy to SmallRun](https://www.smallrun.app/deploy-button.svg)](https://console.smallrun.app/deploy?repo=https://github.com/smallrun-app/dotnet-room-booking)

A small meeting room booking app made with ASP.NET Core on .NET 10 and
PostgreSQL, ready to deploy on [SmallRun](https://www.smallrun.app).

- Anyone can see when each room is taken, one day at a time.
- A signed-in person also sees who booked a room and the title, can book a room
  in steps of 15 minutes for at most 4 hours and at most 60 days ahead, and can
  cancel their own bookings.
- PostgreSQL refuses two overlapping bookings of a room, even if two people
  book at once.
- The admin can add and remove rooms. The app starts with Oak, Pine and Birch.
- All times are UTC.

SmallRun signs people in and sends who they are in the `X-SmallRun-User-*`
request headers, so the app has no login of its own.

The admin is the person whose user id is in the `ADMIN_USER_ID` environment
variable. A signed-in person sees their user id at the bottom of the page. On
SmallRun, `smallrun.yaml` takes the variable from the secret `ADMIN_USER_ID`.
Without it the app works, and nobody can change the rooms.

## Deploy your own copy

Click the button at the top, or tell your agent:

> Clone https://github.com/smallrun-app/dotnet-room-booking and deploy it to SmallRun. Follow https://www.smallrun.app/AGENTS.md.

- The copy runs in your own SmallRun account and uses your free trial or one of your app slots.
- A new app is public: anyone can open it. To let in only the people you invite, make it private in the console or with `smallrun visibility private`.
- An agent wrote this app from one prompt: see [PROMPT.md](PROMPT.md).

## Run it locally

You need the .NET 10 SDK and Docker.

```sh
docker run -d --name room-booking-db -p 5432:5432 -e POSTGRES_PASSWORD=postgres postgres:17-alpine

export DATABASE_URL=postgres://postgres:postgres@localhost:5432/postgres
export ADMIN_USER_ID=ann
dotnet run
```

Open http://localhost:8080. In a browser you are a visitor who has not signed
in: the sign-in link works only on SmallRun.

## Run the tests

The tests use the same PostgreSQL. They make a database of their own and drop
it at the end. Set `TEST_DATABASE_URL` to use another server.

```sh
dotnet test tests
```

## Try it as a signed-in person

Locally, send the headers yourself. Every form needs the antiforgery token in
the page and the cookie that comes with it:

```sh
APP=http://localhost:8080
ANN=(-H "X-SmallRun-User-Id: ann" -H "X-SmallRun-User-Name: Ann" -b cookies.txt -c cookies.txt)
DAY=$(date -u -d tomorrow +%F 2>/dev/null || date -u -v+1d +%F)   # tomorrow, on Linux or macOS
TOKEN=$(curl -s "${ANN[@]}" $APP/ | sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' | head -1)

# Book Oak, which is room 1. The answer is a redirect to the day.
curl -i "${ANN[@]}" "$APP/?handler=Book" -d __RequestVerificationToken=$TOKEN \
  -d roomId=1 -d title=Standup -d day=$DAY -d start=09:00 -d end=09:30

# See the day as Ann, then as a visitor who has not signed in.
curl "${ANN[@]}" "$APP/?day=$DAY"
curl "$APP/?day=$DAY"

# Cancel booking 1.
curl -i "${ANN[@]}" "$APP/?handler=Cancel" -d __RequestVerificationToken=$TOKEN -d id=1 -d day=$DAY

# Add a room, as the admin.
curl -i "${ANN[@]}" "$APP/?handler=AddRoom" -d __RequestVerificationToken=$TOKEN -d name=Elm
```

On SmallRun these headers cannot be faked: SmallRun removes the ones a client
sends.
