# Code signing policy

Releases of PhonoCrate are currently not signed, so Windows may warn about an unknown app. This page describes the rules we follow and how you can check a download.

## Team roles

- Committers and reviewers: [SPoA.app](https://github.com/spoa-app)
- Approvers: [SPoA.app](https://github.com/spoa-app)

Changes proposed by others are reviewed by a team member before they are merged. Should releases be signed in the future, every signing request will be approved manually. Team members use multi-factor authentication.

## Build

Releases are built from the public source code by [GitHub Actions](.github/workflows). The SHA-256 checksum of every file is listed with the [release](https://github.com/spoa-app/phonocrate/releases).

## Privacy

See the [privacy policy](Datenschutz/en.md). It is also shown during setup.
