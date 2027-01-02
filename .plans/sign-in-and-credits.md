# Sign-in and AI credits

- Issue: none
- Status: Active
- Started: 2027-01-01

## Goal

`paramorph-server` can take in this repo and then knows who a person is, and how many AI credits that person has left.

The goal for all repos, what the owner decided and the order are on [one page in paramorph-studio](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/.plans/sign-in-and-credits/README.md).

## Out of scope

- The program that runs online, its container image and the screens. They belong to `server` and `app`.
- Scripts and staff tools.

## Approach

ASP.NET Core Identity stores the accounts, hashes the passwords, makes the links in emails and seals the cookie. This repo adds thin routes, the limits and the tables. The server calls three methods: `AddParamorphIdentity`, `UseParamorphIdentity` and `MapParamorphIdentity`.

| Part | Answers |
| --- | --- |
| [Sign-in](sign-in-and-credits/sign-in.md) | The three ways in, confirming the address, forgotten password, connecting accounts, sign-out, deleting the account |
| [Credits](sign-in-and-credits/credits.md) | The count, the rule for the last credit, and the interface for the AI |
| [Database](sign-in-and-credits/database.md) | The tables, the two users and the migrations |
| [API](sign-in-and-credits/api.md) | The routes under `/api` and their answers |
| [Security](sign-in-and-credits/security.md) | Guessing attacks, cookies, requests from other sites, and who may see what |
| [Tests](sign-in-and-credits/tests.md) | What is tested |

Links to plans in other repos go to `develop`. They work once the pull request with that plan is merged.

## Steps

- [x] Accounts, their tables, and sign-in with email and password
- [ ] Google and GitHub, and connecting them to an account
- [ ] The credits and their interface
- [ ] Deleting an account

The last three wait until the owner has read how the repos connect, in `docs/architecture.md` of paramorph-studio.

## Done when

- `dotnet test` passes, with a real PostgreSQL 17.
- 50 wrong passwords at once, in different spellings of one address, lead to 5 checks and then a pause.
- 40 calls at once for one last credit give exactly one yes.

## Decisions

- **The stamp is compared by our own four lines.** Identity's `SecurityStampValidator` needs a cookie for a second step at sign-in, which does not exist here. Without it, a browser that was signed out elsewhere got a server error. The comparison itself is still Identity's.
- **The common passwords come from the UK's National Cyber Security Centre**, through [SecLists](https://github.com/danielmiessler/SecLists/blob/master/Passwords/Common-Credentials/100k-most-used-passwords-NCSC.txt) (MIT license). Of its 100,000 entries only 85 are kept: those with 15 characters or more that are patterns on the keyboard or common words. Shorter passwords are refused anyway. The source was made from leaked passwords, so entries that look like a name, an address or a phone number do not belong in a public repo.
- **The limits for a visitor are endpoint filters**, and not the framework's middleware. A route can have several of them, and the server cannot forget to switch them on.
- **A body that cannot be read is refused before it is counted.** The framework reads the body before any filter runs. Such a request reaches neither the database nor a password.
- **Every request for a link counts for the day**, also when no email goes out. A stranger could otherwise use up the day except for one email, ask for an address, and see from the next answer whether it has an account.
- **An email is sent before the answer, within a fixed time.** The [security page](sign-in-and-credits/security.md#nobody-learns-who-has-an-account) says why it is not sent in the background.
- **The emails of a day are settings.** The email service counts all environments together, so a test environment needs smaller numbers than the public one.
- **The notes about migrations are in a schema of their own**, in which the server has no rights.
