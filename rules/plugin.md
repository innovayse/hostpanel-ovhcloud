# The plugin

> **Required:** every member documented, every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md) · [testing.md](testing.md)

This repository holds one Hostpanel provisioning plugin for OVHcloud Public Cloud instances, published by Innovayse. The
plugin contract is the `Hostpanel.Sdk` NuGet package, pinned to one released version in `Directory.Packages.props`. Move
the pin deliberately, with a `CHANGELOG.md` entry.

## Layout

```
src/Innovayse.Hostpanel.Plugins.Ovhcloud/
  plugin.json                  the manifest the host reads
  Domain/                      pure rules and value types: names, regions, references, status words, SSH keys, user data, addresses, error classification, results
    Enums/                     the enums, with explicit values
    Exceptions/                the one exception for an answer that leaves the outcome unknown
  Application/                 the entry point (OvhcloudProvisioningProvider) and the behaviour it orchestrates
    Interfaces/                ports: the calls the plugin makes to the platform, as IOvhcloudApi, and the marks, as IOvhcloudMarks
  Infrastructure/              everything that touches the outside world: the signer, the sender, the waiter, the client
    Configuration/             the API hosts, the endpoint and credentials, headers, paths, query names, operation labels, polling and read limits
    Dtos/                      the platform's JSON shapes (the Wire records), mapped to Domain types before they leave
    Storage/                   the suspended mark of an instance in the host's plugin store
tests/Innovayse.Hostpanel.Plugins.Ovhcloud.Tests/   mirrors src/, plus Architecture/ and Support/
```

Dependencies point inward only: Infrastructure may use Application and Domain, Application may use Domain, Domain uses
nothing of ours. The entry point is the one Application class allowed to build the Infrastructure client, because the host
creates the plugin and the plugin has to compose itself. `Architecture/LayerDependencyTests` enforces this.

## The manifest (`plugin.json`)

- `id` is the plugin id: lower case, digits and single hyphens, never changed after release.
- `author` is `Innovayse`. `type` is `Provisioning`. `capabilities` lists `virtualServer`, `virtualServerList`,
  `virtualServerConsole` and `virtualServerSshKeyRequired`. `serverModules` lists the module ids the plugin serves. `serverAccountIdLabel` turns on the
  project id field of the server form.
- `entryPoint` is the full name of the provider class and must be updated if the class moves.
- `version` equals `<Version>` in the project file and the release tag, without the `v`.

## What a plugin may and may not do

- **Never carry the host's assemblies.** The SDK is referenced with `ExcludeAssets="runtime"`: the host already loads it.
- **Reach the platform only through `IPanelTransport`.** The plugin never creates its own `HttpClient`.
- **Credentials go only to an OVHcloud API host on 443 over HTTPS**: `eu.api.ovh.com`, `ca.api.ovh.com` or
  `api.us.ovhcloud.com`. A server record that names another host or port, or is saved without SSL, gets no endpoint. An
  answer that finally came from another address, and a redirect, are thrown.
- **Every call is signed** with the application secret and the consumer key as the API documents; the secret never travels
  and the consumer key travels only in its header. The API's clock is read once per operation (`GET /auth/time`, unsigned)
  and the difference is applied to every time stamp.
- **A transport fault is wrapped, never passed on.** Every unknown outcome is an `OvhcloudApiException` with a kind
  (`RateLimited`, `ServerError`, `Unreachable`, `TimedOut`, `Unsettled`, `Unexpected`) and no inner exception, and
  Application catches that type only.
- **JSON is read exactly**: plain `JsonSerializerOptions`, member names in their own case, numbers from numbers only.
- **Time is the injected `TimeProvider`**: the time stamps, the deadline of a call, the pause between two reads and the
  total time of a wait. Tests move a fake clock and wait for nothing.
- **No root password is ever sent.** The platform cannot set or reset one on a Public Cloud instance; the client's SSH key
  is authorized through cloud-init user data, which never holds a secret because it is readable from inside the instance.
- **Never log or report a credential, a signature, a console address or a password, and never put one in an address.**
- **Refusals, missing servers and unsupported operations are outcomes**, never exceptions. Throw only when the result is
  unknown, so the host retries and a create that has not finished leaves the service pending.
- **A refusal is decided from the HTTP status and the shape of the error body**: a 404 whose `class` is `Client::NotFound`,
  and a 401 or 403 in the platform's error shape. The `message` is never read, returned or logged. Every other answer is
  thrown.
- **Capacity is decided before a create** from the documented `available` and `quota` of the flavor (`LimitReached`).
- **Every read of an answer is bounded** by a size limit and by a deadline.
- **A state change is waited for within a bounded time** and a change that has not happened by then is thrown.
- **A vendor word is read by its exact name** (a `switch` on constants), never with `Enum.TryParse`.
- **Every operation is idempotent**, as the SDK contract states. A create is keyed on the instance name in the region,
  because the API has no tag or label on an instance.
- **OVHcloud bills an instance until it is deleted**, stopped or not, so terminate really deletes, and a missing instance is
  recognised only from the platform's own `404`.
- **No external product names, internal system names or real server data** in code, comments, fixtures or documentation.

## Signing and release

An uploaded package carries a detached Ed25519 signature, `plugin.sig`, at its root, made by the release workflow in the
protected `release` environment. The private key never enters this repository.

1. Bump `<Version>` in the project file, `version` in `plugin.json`, and add a `CHANGELOG.md` section headed `## [X.Y.Z]`
   with at least 10 characters of notes.
2. Merge to `main`; `ci.yml` must be green.
3. Push the tag `vX.Y.Z`. `release.yml` verifies the versions, builds and tests, then stops at the `release` environment,
   signs the package and uploads it to the plugin marketplace.
