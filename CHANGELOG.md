# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - Unreleased

### Added

- OVHcloud Public Cloud virtual server plugin on Hostpanel SDK 3.19.0 (`IVirtualServerPlugin`, `IVirtualServerListPlugin`,
  capability `virtualServerConsole`): create keyed on the instance name with the client's SSH key in cloud-init user data,
  start, stop, soft reboot, suspend and unsuspend through a mark in the plugin store, delete, reinstall, resize, a VNC
  console session, usage (power state, flavor memory and disk, outgoing traffic of the month), flavor and image lists of
  the configured region, instance listing and a connection test.
- Capability `virtualServerSshKeyRequired` and `VirtualServerInstance.SshKeyOnly` on every create answer, so the host
  requires the client's SSH key and neither stores nor shows a root password. Needs `Hostpanel.Sdk` 3.19.0 and host 0.12.0.
- Requests signed with the application key, the application secret and the consumer key as the API documents, with the
  API's clock read once per operation. The API region is the host name of the server record (Europe, Canada or United
  States).
- A rebuild ignores `VirtualServerRebuildContext.SshPublicKey`: the OVHcloud reinstall call takes the image only, so the
  key of the create stays the way in.
