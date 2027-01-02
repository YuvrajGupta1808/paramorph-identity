# paramorph-identity

Sign-in and accounts for Paramorph. It is part of [Paramorph Studio](https://github.com/YuvrajGupta1808/paramorph-studio), an open-source CAD app (a program for designing parts) for single 3D parts, and a personal project by Yuvraj Gupta.

## Why it is a separate repo

It has one job: to know who a person is. Projects and files are the job of `server`. The app has no accounts today, and drawing a part will not need one ([REL-7](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/docs/product-requirements.md#rel-putting-it-online)).

## Status

### Works today

- Sign up with an email address. The password is chosen after opening the link in the email.
- Sign in with the address and the password, and set a new password through a link.
- Sign out, in one browser or in all of them. A session ends after 14 days.
- Limits against guessing passwords and flooding mailboxes.

Nothing is online, and no program runs this code yet.

### Planned

- Sign in with Google and with GitHub.
- AI credits for each account, and deleting an account.

The plan is in [.plans/sign-in-and-credits.md](.plans/sign-in-and-credits.md). The requirements are [ACC-1 to ACC-4](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/docs/product-requirements.md#login-and-accounts). They belong to the first public version, not to the first small version that runs on one computer.

## Run and test

It is a library and does not run by itself. The tests need the .NET 10 SDK and a running Docker, in which they start a PostgreSQL 17:

```bash
dotnet test
```

An older Docker answers "client version is too new". Then name the version it asks for, for example `DOCKER_API_VERSION=1.43 dotnet test`.

After a change to the tables, write a migration and format it:

```bash
dotnet tool restore
dotnet ef migrations add NameOfTheChange --project src/Paramorph.Identity --output-dir Repositories/Migrations
dotnet format
```

### What a server needs

It reads the settings with `IdentitySettingsReader.Read`, and passes them to `AddParamorphIdentity`. Then it calls `UseParamorphIdentity` and `MapParamorphIdentity`. Before a new version starts, `IdentityDatabase.MigrateAsync` brings the tables up to date, with the connection of the user `server_migrations`.

| Setting | Example | What it is |
| --- | --- | --- |
| `PARAMORPH_APP_URL` | `https://app.example.invalid` | The only address that may call the API |
| `PARAMORPH_DATABASE_CONNECTION` | `Host=localhost;Database=paramorph;Username=server_app;Password=test-password-not-real` | The database, as the user `server_app` |
| `PARAMORPH_EMAIL_API_KEY` | `test-key-not-real` | The key of the email service Resend |
| `PARAMORPH_EMAIL_FROM` | `hello@example.invalid` | The sender of the emails |
| `PARAMORPH_KEY_CERTIFICATE` | `-----BEGIN CERTIFICATE-----` and so on | One PEM text that holds both the certificate and its private key. It seals the keys for cookies and links |
| `PARAMORPH_PASSWORD_EMAILS_PER_DAY` | `20` | Links for a new password in a day, for all accounts together |
| `PARAMORPH_SIGN_UP_EMAILS_PER_DAY` | `40` | Links for a sign-up in a day, for all accounts together |
| `PARAMORPH_STAFF_CONTACT_EMAIL` | `staff@example.invalid` | The address people write to for help |

On one computer (`isDevelopment`) the two for emails and the certificate may be missing. Emails then go to files in the folder `.emails` beside the server, which git ignores.

Behind a proxy, the server has to set the visitor's own address before `UseParamorphIdentity`. Otherwise all visitors count as one.

`database/create-users.sql` makes the two database users. It sets no passwords, and its first lines say how to do that. The server reads and writes rows, and only the migrations may change tables.

## How it fits with the other repos

None of these connections exists yet. The server will call `AddParamorphIdentity`, `UseParamorphIdentity` and `MapParamorphIdentity`. This is the plan:

- [app](https://github.com/YuvrajGupta1808/paramorph-app): will show the sign-in to people.
- [infra](https://github.com/YuvrajGupta1808/paramorph-infra): will describe the Google Cloud setup that sign-in runs on.
- [server](https://github.com/YuvrajGupta1808/paramorph-server): will use the identity to show people only their own projects ([ACC-5](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/docs/product-requirements.md#login-and-accounts)).

The full list of repos is in [paramorph-studio](https://github.com/YuvrajGupta1808/paramorph-studio/tree/develop#repositories).

## License

MIT, as [chosen for every Paramorph repo except `app`](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/docs/product-requirements.md#limits-to-work-within). The text is in [paramorph-studio's LICENSE](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/LICENSE).
