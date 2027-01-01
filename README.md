# paramorph-identity

Sign-in and accounts for Paramorph. It is part of [Paramorph Studio](https://github.com/YuvrajGupta1808/paramorph-studio), an open-source CAD app (a program for designing parts) for single 3D parts, and a personal project by Yuvraj Gupta.

## Why it is a separate repo

It has one job: to know who a person is. Projects and files are the job of `server`. The app has no accounts today, and drawing a part will not need one ([REL-7](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/docs/product-requirements.md#rel-putting-it-online)).

## Status

### Works today

No code yet. Apart from this README, the repo holds only shared setup files, such as the CI workflows (automatic checks on GitHub), the coding rules in `CLAUDE.md` and the template for plans.

### Planned

- Sign in with Google, and with an email address for people without Google.
- Sign out, on one device or on all of them.
- Safe sign-ins: they expire, and no readable password is stored.

The requirements are [ACC-1 to ACC-4](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/docs/product-requirements.md#login-and-accounts). They belong to the first public version, not to the first small version that runs on one computer.

## Run and test

There is nothing to run or test yet. The first code brings its build and test commands in the same pull request. Until then, CI checks only [the pull request itself](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/standards/README.md#the-pipeline).

## How it fits with the other repos

None of these connections exists yet. This is the plan:

- [app](https://github.com/YuvrajGupta1808/paramorph-app): will show the sign-in to people.
- [infra](https://github.com/YuvrajGupta1808/paramorph-infra): will describe the Google Cloud setup that sign-in runs on.
- [server](https://github.com/YuvrajGupta1808/paramorph-server): will use the identity to show people only their own projects ([ACC-5](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/docs/product-requirements.md#login-and-accounts)).

The full list of repos is in [paramorph-studio](https://github.com/YuvrajGupta1808/paramorph-studio/tree/develop#repositories).

## License

MIT, as [chosen for every Paramorph repo except `app`](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/docs/product-requirements.md#limits-to-work-within). The text is in [paramorph-studio's LICENSE](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/LICENSE).
