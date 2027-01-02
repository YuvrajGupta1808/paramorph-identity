# Security

Part of [Sign-in and AI credits](../sign-in-and-credits.md). The server is open to the whole internet, and its code is public. So every rule here holds also against somebody who has read it. "Tried" means the same as in [Sign-in](sign-in.md). What protects the page itself is in the [app's plan](https://github.com/YuvrajGupta1808/paramorph-app/blob/develop/.plans/sign-in-screens.md#the-page-itself).

## Guessing and flooding

| What | Limit | Counted in |
| --- | --- | --- |
| Wrong passwords for one account | 5, then 5 minutes pause | The database, by Identity |
| Password checks for one address at the same time | 1. Three more wait, the rest get `429`, also for an unknown address ([rules](sign-in.md#sign-in-with-email)) | The server's memory |
| Sign-in tries from one visitor | 10 a minute | The server's memory |
| New accounts from one visitor, in any of the three ways | 10 an hour | The server's memory |
| Links that one visitor asks for, whether an email goes out or not | 10 a day | The server's memory |
| All requests from one visitor | 120 a minute | The server's memory |
| Links to one account | 3 an hour and 10 a day | The table `email_sends` |
| Emails of one kind, all accounts together | [Its share](#the-emails-of-a-day), a setting | The table `email_sends` |

- ASP.NET Core's own rate limiter does the counting in memory. Each copy of the server [counts alone](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0), and a copy that stops forgets. So these limits only slow somebody down. Those in the database hold, because [counting and adding are one step](database.md#tables).
- At an office or a school many people can look like one visitor. The message for `429` on sign-up says to try later.
- For IPv6 only the first 64 bits count as the visitor. One ordinary line has all addresses behind them. Where the address comes from is the job of the [server](https://github.com/YuvrajGupta1808/paramorph-server/blob/develop/.plans/sign-in-server.md#the-address-of-a-visitor).

## The emails of a day

The email service sends 100 emails a day for free, for all environments together. Each kind has its own share, which is a setting. These are the numbers for a single environment:

| Kind | Share | Emails at most |
| --- | --- | --- |
| Links for sign-up | 40 | 40 |
| Links for a forgotten password | 20 | 40, because each new password causes an email that tells about it |
| Connected or removed ways in | 20, and 5 for one account | 20 |

- So an email that warns somebody is never left out for lack of room. When the last share is used up, connecting and removing wait until the next day.
- Warnings do not count for the links of an account. Otherwise three requested links would silence them.
- The server's log says when a share is used up, and the setup at Google sends the owner a message about it.

## Passwords

- At least 15 characters, as [NIST asks](https://pages.nist.gov/800-63-4/sp800-63b.html) when a password is the only check, and no rules about signs or digits. The person's own address is refused, and so is a password on a public list of common ones. `common-passwords-source.txt` beside the list says where it comes from and what was left out.
- Identity hashes them with PBKDF2. Its default of 100,000 rounds (tried) is raised to the [220,000 that OWASP names](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html). That is a setting of Identity.
- A password is never in a log, an email or an answer.

## Nobody learns who has an account

Sign-in, sign-up and reset give the same answer for a known and an unknown address. A failed sign-in answers after 1 second at the earliest, and the two routes that send links after 4 seconds, so that the time reveals nothing either. Sending an email is given up after 3 seconds, so a slow email service shows nothing. Only when the database needs more than the second that is left can a difference show. That is accepted.

Sending in the background, after the answer, would be quicker for the person. Cloud Run [stops the processor](https://docs.cloud.google.com/run/docs/configuring/billing-settings) between requests in the setting that this plan pays for, so such an email could wait for hours.

## Cookies

| Setting | Session cookie |
| --- | --- |
| Name | `__Host-paramorph-session`. A browser accepts this prefix only for a secure cookie of exactly this server |
| `HttpOnly` | On: scripts in the page cannot read it |
| `Secure` | On: only over HTTPS |
| `SameSite` | `Lax`: requests from other sites come without it |
| Ends | 14 days after the sign-in, without being extended |

- The server makes a new cookie at each sign-in and takes over nothing from before. So nobody can slip a prepared session to somebody.
- The cookie holds the account's ID and its security stamp, sealed by the framework. The server compares the stamp on every request and does not send the cookie again.
- The cookie for the anti-forgery token has the `__Host-` prefix too.
- **A known limit:** "Sign out" removes the cookie from the browser. A copy that somebody stole before would still work until it ends, or until "Sign out everywhere" or a new password. Closing this needs a session store of our own, which this plan leaves out because no home-made session code was asked for. `HttpOnly` and `Secure` make such a theft hard.

## Requests from other sites

Three checks, so that no single one carries it all:

1. `SameSite=Lax` on the cookie.
2. ASP.NET Core's anti-forgery token on every request that changes something, in the header `X-Anti-Forgery-Token` or in the form. The framework's own switch lets JSON and `DELETE` requests through without it (tried). So one filter for all routes calls `ValidateRequestAsync`. This also holds before the sign-in.
3. The `Origin` of such a request has to be the app's address. Cross-origin reading is allowed for that one address only.

The start of Google and GitHub is such a request too. Otherwise a foreign page could connect its own GitHub account to somebody's account.

## Google and GitHub

- The framework protects the way there and back with `state` and PKCE.
- The addresses to return to are fixed, and registered exactly.
- Accounts are never connected only because the addresses are equal.

## People see only their own things

- Every query for an account's data uses the ID from the session.
- Routes are closed unless they are opened by name. A test goes through all routes and compares the open ones with the list in [API](api.md#routes).
- For later data such as projects, an address of somebody else's project answers `404`, the same as one that does not exist (ACC-5).

## Logs and updates

- The server's log holds account IDs, the kind of event and the result. It holds no address, password, token, cookie or body. On one computer emails go to files in the folder `.emails`, which git ignores, because their links open an account.
- Logged for each account: sign-in, failed sign-in, pause, new password, connected or removed way in, sign-out everywhere, deletion.
- Google can write a log of all requests, with the internet address of each visitor. The setup [switches it off](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/.plans/sign-in-and-credits/infra.md#no-log-of-requests).
- An email tells the person about a new password and a connected or removed way in.
- [Updates](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/.plans/sign-in-and-credits/infra.md#the-shared-ci) come through Dependabot.

## What stays open

- Robots can sign up with real mailboxes. The limits slow them down. A puzzle at sign-up, such as a captcha, comes only when it happens.
- A few visitors together can use up the day's links, and nobody else can sign up by email or get a new password until the next day. This is accepted for a first version: a lower limit for one visitor would block offices and schools, and signing in goes on, with a password as well as with Google and GitHub.
- There is no second step at sign-in. Google and GitHub accounts can have their own.
- Somebody who controls a person's mailbox can set a new password. That is so wherever a reset goes by email.
