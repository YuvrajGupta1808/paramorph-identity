# Sign-in and AI credits

- Issue: none
- Status: Active
- Started: 2027-01-01

## Goal

`paramorph-server` can take in this repo and then knows who a person is, and how many AI credits that person has left.

The whole plan, for all repos, is [paramorph-studio's plan for sign-in and credits](https://github.com/YuvrajGupta1808/paramorph-studio/pull/79). This file holds only what concerns this repo.

## Out of scope

- The program that runs online, its container image and the screens. They belong to `server` and `app`.
- Scripts and staff tools.

## Approach

ASP.NET Core Identity stores the accounts, hashes the passwords, makes the links in emails and seals the cookie. This repo adds thin routes, the limits and the tables. The server calls three methods: `AddParamorphIdentity`, `UseParamorphIdentity` and `MapParamorphIdentity`.

## Steps

- [x] Accounts, their tables, and sign-in with email and password
- [x] Google and GitHub, and connecting them to an account
- [x] The credits and their interface
- [ ] Deleting an account

## Done when

- `dotnet test` passes, with a real PostgreSQL 17.
- 50 wrong passwords at once, in different spellings of one address, lead to 5 checks and then a pause.
- 40 calls at once for one last credit give exactly one yes.

## Decisions

- **The stamp is compared by our own four lines.** Identity's `SecurityStampValidator` needs a cookie for a second step at sign-in, which does not exist here. Without it, a browser that was signed out elsewhere got a server error. The comparison itself is still Identity's.
- **The common passwords come from the UK's National Cyber Security Centre**, through [SecLists](https://github.com/danielmiessler/SecLists/blob/master/Passwords/Common-Credentials/100k-most-used-passwords-NCSC.txt) (MIT license). Of its 100,000 entries only the 326 with 15 characters or more are kept, because shorter ones are refused anyway. Entries with an `@` are left out, because they can be somebody's address.
- **The limits for a visitor are endpoint filters**, and not the framework's middleware. A route can have several of them, and the server cannot forget to switch them on.
- **A body that cannot be read is refused before it is counted.** The framework reads the body before any filter runs. Such a request reaches neither the database nor a password.
- **GitHub uses .NET's own OAuth code**, and not the community package. That package picks the primary address without looking at whether GitHub confirmed it, so the addresses are read here anyway, and nothing else of it is needed.
- **The time of the sign-in is the cookie's `IssuedUtc`.** Identity's `SecurityStampValidator` would reset it with each request, and it is not used here. A test signs in, sends a request in between, and is refused after 11 minutes.
- **One account of each provider.** A way in is removed by the name of its provider, so a second Google account at one Paramorph account would be ambiguous.
- **The emails of a day are settings.** The email service counts all environments together, so a test environment needs smaller numbers than the public one.
- **An account gets its credits in the same save.** So no account is ever without a count, also when the server stops in between.
