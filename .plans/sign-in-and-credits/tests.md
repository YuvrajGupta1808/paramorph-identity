# Tests

Part of [Sign-in and AI credits](../sign-in-and-credits.md). `dotnet test` runs all of them, on one computer and in CI. No test calls the real Google, GitHub or email service, and none uses a real person's data.

## Unit tests

With a fake email sender and no database. Our own code gets a fake clock. Identity uses the computer's clock for the pause and the links (tried), so those are tested with the database below.

| Area | Shown by a test |
| --- | --- |
| Sign-in | Wrong password, unknown address, not confirmed and paused give the same answer, at the earliest after 1 second |
| Passwords | 14 characters are refused, 15 and 128 accepted, 129 refused. A common one and the own address are refused |
| Addresses | `o'brien@example.com` is accepted. `Ada <ada@example.com>`, `maſſey@example.com` and 255 characters are refused |
| Google and GitHub | Each row of the [table](sign-in.md#google-and-github), and an account that is connected elsewhere |
| Ways in | The last one cannot be removed |
| Emails | The sender for one computer writes the link to an ignored file and not to the log. The email service is given up after 3 seconds |
| Visitors | For each [limit of one visitor](security.md#guessing-and-flooding) the last allowed request passes and the next one is refused |
| Visitors | Two IPv6 addresses with the same first 64 bits count as one |
| Settings | Outside Development each missing or impossible value stops the start, and the message does not hold the value |

## Integration tests

With a real PostgreSQL in Docker (`Testcontainers.PostgreSql`) and the real routes. They are a project of their own. CI runs them too, because GitHub's Linux machines have Docker.

| Area | Shown by a test |
| --- | --- |
| Last credit | 40 requests at once for one credit: one `Used`, 39 `OutOfCredits`, and the count is at its limit |
| Credits | The same request twice costs one credit. Giving back ten times at once returns one. One that was never used is `NothingToReturn` |
| Credits | Database away: `Unavailable`. Account deleted: `AccountDeleted`. No exception reaches the caller |
| Guessing | 50 wrong passwords at once from 50 visitors, three times, with the address in different upper and lower case. Of each round 4 get their turn, and together 5 passwords are checked, then the pause. It ends when `lockout_ends_at` is moved into the past |
| Guessing | From a browser that is signed in, no more than 5 are checked either |
| Guessing | 10 tries at once give the same statuses for a known and an unknown address |
| Sign-up | Two at once with the same address: `202` twice and one account |
| Links | A link sets a password once. It does not work twice, nor after its time, tested with a life of zero |
| Links | A second request does not harm the first link. After a new password no older link works |
| Links | A known and an unknown address get the same status and body, and after the same time while the email service hangs |
| Links | A request counts for the day also when the address is unknown or had its links for the hour |
| Emails | The 4th link to an account in an hour, the 41st sign-up link and the 21st password link in a day are not sent, also with 20 requests at once. Connecting GitHub is refused when the share for these emails is used up. Deleting an account does not lower the day's count |
| New password | It signs in here, signs out a second browser and ends a pause |
| Session | The cookie has each setting in [Security](security.md#cookies). It changes at each sign-in, is not sent again in between, and ends after 14 days of daily use |
| Session | A slow answer that ends after "Sign out" does not sign in again |
| Session | 11 minutes after the sign-in, with another request in between, connecting, removing and deleting are refused |
| Session | After "Sign out everywhere", a removed way in or a deletion, the next request of a second browser is refused |
| Requests | The 121st request of a visitor in a minute and the 11th request for a link are refused, and so is a body of one byte over 16 KB |
| Other sites | Without the token, with the token of somebody else and with a foreign `Origin`, each changing route refuses, also for JSON and `DELETE` |
| Own things | Two accounts see only their own state. Every route that is not on the open list refuses a visitor |
| Google and GitHub | The whole way with a fake provider on the same computer, also with a wrong `state` |
| Small window | Each refusal leads to the closing page with its result, never to JSON |
| Deletion | No row with the account's ID is left in any table |
| Database | The SQL file makes the two users, and the migrations run as `server_migrations` |
| Database | The migrations run on an empty database. `server_app` cannot create or change a table, nor the notes about the migrations |
