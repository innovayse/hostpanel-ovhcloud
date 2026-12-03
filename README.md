# Hostpanel OVHcloud plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A virtual server plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs servers as OVHcloud Public Cloud
instances. It is owned and published by Innovayse. It is an external plugin: a separate .NET class library that references
only the published `Hostpanel.Sdk` package and implements `IVirtualServerPlugin` and `IVirtualServerListPlugin`. It is not
part of the Hostpanel host.

- Plugin id: `ovhcloud`, type `Provisioning`, capabilities `virtualServer`, `virtualServerList`,
  `virtualServerConsole` and `virtualServerSshKeyRequired`, server module `ovhcloud`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`. Minimum host 0.12.0.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

> **Tested against a real OVHcloud account: no.** The tests run against a fake written from OVHcloud's published API
> schema (`https://eu.api.ovh.com/1.0/cloud.json`, `https://eu.api.ovh.com/1.0/auth.json`) and its documented signing
> rule. The points under "Assumptions to verify" must be checked on a real project before the first release.

## Why Public Cloud and not VPS

OVHcloud sells two kinds of virtual server. The plugin drives **Public Cloud instances** (`/cloud/project/{serviceName}/instance`),
because only they can be created and deleted by an API call. A **VPS** (`/vps`) is ordered through the order cart and
paid like any other OVHcloud order, and its termination is confirmed by a token sent by e-mail to the account holder
(`/vps/{serviceName}/terminate` then `confirmTermination`), so a plugin cannot create or delete one on its own.

## Credentials (server record)

One server record is one OVHcloud account in one API region and one Public Cloud project.

| Server form field | Value |
|---|---|
| Host name | The API region: `eu.api.ovh.com` (Europe), `ca.api.ovh.com` (Canada) or `api.us.ovhcloud.com` (United States). No other host is accepted. |
| SSL / port | SSL on; the port empty or 443. |
| Username | The **application key**. |
| Access hash | The **application secret**. Stored encrypted by the host, printed masked, never logged. |
| API token | The **consumer key**. Stored encrypted by the host, printed masked, never logged. |
| Public Cloud project id | The project id (the `serviceName`, 32 hexadecimal characters). |

Create the three keys on the token page of the region (for Europe `https://eu.api.ovh.com/createToken/`) with these
rights, `{projectId}` being the project:

- `GET /cloud/project/{projectId}/*`
- `POST /cloud/project/{projectId}/instance` and `POST /cloud/project/{projectId}/instance/*`
- `DELETE /cloud/project/{projectId}/instance/*`

Every request is signed as the API documents:
`X-Ovh-Signature = "$1$" + SHA1_HEX(applicationSecret + "+" + consumerKey + "+" + METHOD + "+" + fullAddress + "+" + body + "+" + timestamp)`,
with `X-Ovh-Application`, `X-Ovh-Consumer` and `X-Ovh-Timestamp`. The API's clock is read once per operation with the
unsigned `GET /auth/time` and the difference to the host's clock is applied to every time stamp. The application secret is
never sent.

## Settings

| Key | Meaning |
|---|---|
| `region` | The Public Cloud region new instances are created in and whose flavors and images are listed, for example `GRA11`. Upper case letters, digits and hyphens. Required. |

## What it does

The provisioning reference of a virtual server is its instance id (a UUID). A plan is a flavor **name** (for example
`b3-8`), which is the same in every region; an image is an image **id** of the configured region.

| Host operation | API call | Notes |
|---|---|---|
| Create | `GET /instance?region=`, `GET /flavor?region=`, `GET /image/{id}`, `POST /instance`, `GET /instance/{id}` | Keyed on the name in the region: one instance under the name is the earlier attempt (`AlreadyApplied`), two make it `NameInvalid`. The flavor must be a Linux flavor of the region (`PackageUnknown`), in stock and within the project quota (`available`, `quota`; otherwise `LimitReached`). The image must be active in the region (`ImageUnknown`). The client's SSH key is required and goes in cloud-init `userData`. The call waits up to five minutes for `ACTIVE` with a public IPv4 address. |
| Start, stop | `POST /instance/{id}/start`, `.../stop` | State read first; already in the wanted state is `AlreadyApplied`. Waits until `ACTIVE` or `SHUTOFF`. |
| Reboot | `POST /instance/{id}/reboot` `{"type":"soft"}` | Not waited for. An instance that is off is refused (`Other`). |
| Suspend, unsuspend | plugin store, `stop` | Suspend sets the mark `instance:<id>:suspended` first, then stops the instance. Start, reboot, rebuild, plan change and console are refused with `AccessDenied` while it is set. Unsuspend clears the mark and does not start the instance. |
| Terminate | `DELETE /instance/{id}` | Really deletes and waits until the platform answers its own `404` or shows `DELETED`. Already gone is `AlreadyApplied`. |
| Rebuild | `POST /instance/{id}/reinstall` `{"imageId"}` | Waits until the instance has been seen changing and is `ACTIVE` again. Answers no password. |
| Change plan | `POST /instance/{id}/resize` `{"flavorId"}` | Flavor of the same name in the instance's region. A smaller disk is refused (`Other`) before anything is sent. Waits until the instance is on the flavor and settled. |
| Reset root password | none | `NotSupported`: the API has no such call (see below). |
| Console | `POST /instance/{id}/vnc` | A running instance only. The HTTPS address is a secret: masked when printed, never logged. The API gives no expiry. |
| Usage | `GET /instance/{id}`, `GET /flavor/{id}` | Power state, memory and disk of the flavor, `currentMonthOutgoingTraffic`. No processor load and no memory or disk in use: the API has no figures for them. |
| Plans, images | `GET /flavor?region=`, `GET /image?osType=linux&region=` | Linux flavors in stock and active Linux images of the configured region, each once. |
| List servers | `GET /instance`, `GET /flavor` | Every region of the project in one page; the API has no paging. |
| Test connection | `GET /instance` | Never throws. `AuthenticationFailed` for refused credentials, `Unreachable` otherwise. |

### Failing safely

A refusal is decided from the HTTP status and the shape of the body only: a `404` whose `class` is `Client::NotFound`,
and a `401` or `403` in the platform's error shape (`AccessDenied`). The `message` is never read, returned or logged.
Everything else (429, 5xx, any other 4xx, a redirect, an answer from another host, a body that is not the platform's JSON,
an answer larger than 8 MiB or slower than 30 seconds, an unreachable platform, a change that has not happened in time) is
thrown as an `OvhcloudApiException` with a kind and no inner exception, so the host retries and a create stays pending.

## Vendor limits (not worked around)

- **No root password.** A Public Cloud Linux image has no root password and the API (version 1.0) has no call that sets or
  resets one: the create body takes `sshKeyId` and `userData`, the reinstall body takes `imageId` only, and rescue mode
  boots another system with a temporary password. So the plugin requires the client's SSH key on a create, never sends the
  root password anywhere (it would be readable from inside the server through the metadata service if put in user data),
  answers `NotSupported` to a reset and answers no password to a create or a rebuild. The client logs in with the key as
  the image's default user (`user` of the image, for example `ubuntu`).
- **A rebuild keeps the key of the create.** The reinstall call takes no key, so the SSH key the host sends with a rebuild
  is ignored, as the SDK allows.
- **No tag or label on an instance.** The create is keyed on the instance name, which the host chooses, stores before the
  first call and keeps unique. Two first attempts that run at the same moment could both find no instance.
- **No processor or memory figures** for an instance in the API, and no expiry for a console address.
- **Stopped instances are billed.** OVHcloud bills an instance until it is deleted, so a suspended server still costs money.
- **Windows** flavors and images are not offered: their licence and password are handled outside this API.

## Assumptions to verify against a real project

- The error bodies are `{"class": "...", "message": "..."}`, a missing instance is `404` with class `Client::NotFound`, and
  refused credentials are `403` with an `errorCode` such as `INVALID_CREDENTIAL` or `NOT_GRANTED_CALL`.
- `flavor.ram` is in GiB as the schema says, and `flavor.disk` is the disk size in GB (the schema describes it as "number
  of disks", which the plugin reads as a size).
- A new instance answers `BUILD` and reaches `ACTIVE` with a public IPv4 address within five minutes.
- `POST .../reinstall` shows a state other than `ACTIVE` (such as `REBUILD`) for at least one poll of five seconds.
- `POST .../resize` changes `flavorId` and ends in `ACTIVE` or `SHUTOFF` within ninety seconds, and the platform confirms
  the resize itself (no `VERIFY_RESIZE` left waiting).
- A capacity or quota refusal that happens only at `POST /instance` despite `available` and `quota` is answered with a
  4xx that is thrown (the create stays pending); the plugin does not read its text.
- `POST .../vnc` answers an absolute `https` address.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`.
