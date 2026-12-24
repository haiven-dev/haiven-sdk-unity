# Haiven SDK for Unity

`com.haiven.sdk` is the Unity Package Manager package for the Haiven client:
game sign-in handoff and the WebGL socket bridge. The package also carries
the engine-free C# core as source in `com.haiven.sdk/Runtime/Core`, which
Unity compiles as the `Haiven.Sdk.Core` assembly. A project that uses the
package must not also import a prebuilt `Haiven.Sdk.Core` assembly.

Documentation: <https://docs.haiven.gg>. The Unity guide is
<https://docs.haiven.gg/engines/unity>. The `haiven` command-line tool is
<https://docs.haiven.gg/install/cli>.

The project you can open today is
[haiven-sdk-unity-bossroom](https://github.com/haiven-dev/haiven-sdk-unity-bossroom),
Unity's Boss Room sample with the Haiven demo packages embedded.
For an existing Unity project, see [Add the package to your own project](#add-the-package-to-your-own-project).

## Install Unity Hub and the Editor

1. Install [Unity Hub](https://unity.com/download) and sign in. A Personal
   license can activate the Editor.
2. Install Unity Editor **6000.0.52f1** (changeset `9e4086222921`). That is
   the editor pinned by `host/ProjectSettings/ProjectVersion.txt` in this
   repository and by `ProjectSettings` in haiven-sdk-unity-bossroom.
   `com.haiven.sdk/package.json` declares `2022.3` as the package minimum;
   6000.0.52f1 is the editor this repository's host and the demo are tested on.
   Install that patch from
   [the 6000.0.52f1 editor archive](https://unity.com/releases/editor/whats-new/6000.0.52f1)
   if Hub does not list it. Include a desktop build-support module for the
   platform you play on. The test host in this repository also expects the
   WebGL module; see `host/README.md`.
3. [Git](https://git-scm.com/) must be on `PATH`. The Boss Room demo also
   needs [Git LFS](https://git-lfs.com/).

Open a project from Hub with **Projects**, then **Add** (or **Add project
from disk**), and choose the folder that contains `Assets`, `Packages`, and
`ProjectSettings`. Select editor `6000.0.52f1` when Hub asks. The first
import is slow.

<!-- generated:handcoding -->

## Hand-code Haiven features

**Unity:** [Set up and sign in](https://docs.haiven.gg/engines/unity) · [Chat](https://docs.haiven.gg/engines/unity/chat) · [Message of the Day](https://docs.haiven.gg/engines/unity/motd) · [Entitlements](https://docs.haiven.gg/engines/unity/entitlements) · [Realtime and sessions](https://docs.haiven.gg/engines/unity/realtime) · [Analytics and telemetry](https://docs.haiven.gg/engines/unity/analytics) · [Account linking and credentials](https://docs.haiven.gg/engines/unity/identity) · [Rewards](https://docs.haiven.gg/engines/unity/rewards) · [Player access](https://docs.haiven.gg/engines/unity/player-access)

<!-- /generated:handcoding -->

## Install the haiven CLI

`haiven` is optional. You do not need it to open the Boss Room demo or to
add a published package. It is one static binary for Linux, macOS, and
Windows. Install, pin, and command notes are at
<https://docs.haiven.gg/install/cli>.

No `haiven` release is published yet. Use Unity Hub and the Editor for the
steps on this page until a release exists.

## Open haiven-sdk-unity-bossroom

Clone Haiven's Boss Room repository. Do not download the
Unity-Technologies Boss Room archive. That archive does not contain the
Haiven packages.

```sh
git lfs install
git clone https://github.com/haiven-dev/haiven-sdk-unity-bossroom.git
```

`ProjectSettings` is at the clone root. The embedded packages are
`Packages/com.haiven.sdk` and `Packages/com.haiven.demo.bossroom`. The demo
package is moderated chat, a live reward claim, and inventory fed by Haiven
item entitlements. Boss Room's own license stays in that repository's
`LICENSE.md`.

The demo reads each public setting from the Editor process environment,
then from the committed asset
`Assets/HaivenGenerated/Resources/Haiven/BossRoomDemoSettings.json`
(`schemaVersion` 1), then from a `.env` file in the project root (the
folder that contains `Assets`). A non-empty field in that asset is used
before `.env`. The Boss Room clone has no `Haiven/HaivenDemoConfiguration`
resource, so that file is not a source. Unity Hub does not pass variables
from a shell you export later, and it does not load `.env`. A stock Hub
open uses the asset. The `.env` below does not configure that open
by itself.

The committed asset points to the local stack:

- `baseUrl` is `http://127.0.0.1:18480/v0`
- `realtimeUrl` is `ws://127.0.0.1:18480/v0/ws`
- `signInUrl` is `http://127.0.0.1:3000/connect/game`
- `redirectUri` is `http://127.0.0.1:47615/haiven/callback`

`appId`, `integrationId`, `communityId`, `channelId`, and `rewardRef` are
filled too. Play talks to those loopback hosts. Those required fields are
present, so the HUD does not show `CONFIG REQUIRED` and does not name the
variables in `.env`.

To make that `.env` apply, either:

- Put the variables in the Editor process environment before the Editor
  starts, and start the Editor from that process. Hub will not see an
  export made after it launched the Editor. A process value overrides the
  asset.
- Or keep opening the project from Hub, and clear the asset fields `.env`
  should fill. Set these strings to `""`, and leave `schemaVersion` at 1
  and `redirectUri` unchanged: `baseUrl`, `realtimeUrl`, `appId`,
  `integrationId`, `communityId`, `channelId`, `rewardRef`, and
  `signInUrl`. Save the file and let the Editor import it, then press Play.
  Empty fields then come from `.env`. Do not commit that edit.

Do not commit `.env`. Do not put an access token, an integration key, or
`HAIVEN_DEMO_ACCESS_TOKEN` in `.env` or in the asset. The player signs in
at runtime, and the token stays in memory.

Ask the Haiven app owner for the ids. Hosts for https://haiven.gg are below. The
integration must allow the redirect exactly, including the port. The
default, already stored in `redirectUri`, is
`http://127.0.0.1:47615/haiven/callback`. Use `127.0.0.1`, not
`localhost`.

```dotenv
HAIVEN_DEMO_BASE_URL=https://haiven.gg/v0
HAIVEN_DEMO_REALTIME_URL=wss://haiven.gg/v0/ws
HAIVEN_DEMO_APP_ID=<app id>
HAIVEN_DEMO_INTEGRATION_ID=<public integration id>
HAIVEN_DEMO_CHANNEL_ID=<channel id>
HAIVEN_DEMO_REWARD_REF=<reward ref>
```

`HAIVEN_DEMO_SIGN_IN_URL` is optional when `signInUrl` in the asset is
empty and the sign-in page shares the API host. At https://haiven.gg that is
`https://haiven.gg/connect/game`. The shipped `signInUrl` blocks that
default, so the browser opens `http://127.0.0.1:3000/connect/game` until
the field is cleared or the Editor process sets the variable.
`HAIVEN_DEMO_COMMUNITY_ID` is optional and is the chat channel's
community. The shipped `communityId` is used until that field is empty or
the Editor process sets the variable.

Add the clone in Unity Hub, open it with **6000.0.52f1**, open
`Assets/Scenes/Startup.unity`, and press Play. If a required value is
still missing after the asset and `.env`, the HUD shows `CONFIG REQUIRED`
and names it.

## Add the package to your own project

A Unity project installs the source package, `com.haiven.sdk`, below. Unity
compiles it with your project. A plain .NET host outside Unity uses the
`Haiven.Sdk` NuGet package from the
[.NET SDK](https://github.com/haiven-dev/haiven-sdk-dotnet#install) instead. That package is compiled from the same .NET Standard 2.1 core.

### Tagged source

1. Open **Window → Package Manager**. From the **+** menu, select
   **Install package from git URL** (called **Add package from git URL** in
   older editors).
2. Paste this release URL and select **Install** (or **Add** in older editors).

   ```text
   https://github.com/haiven-dev/haiven-sdk-unity.git?path=/com.haiven.sdk#v0.1.0-preview.3
   ```

   Keep the release tag in the URL. Unity needs Git on `PATH` and compiles
   the UPM package, including the source core, with your project.

3. Commit `Packages/manifest.json` and `Packages/packages-lock.json`.

### Release download

Download `com.haiven.sdk-0.1.0-preview.3-source.tgz`, the package as C# source, from the
[Unity SDK release](https://github.com/haiven-dev/haiven-sdk-unity/releases/tag/v0.1.0-preview.3).
Unity compiles it with your project. Use **Package Manager → + → Add package from tarball** and select the file.
Verify the tarball with the release's `SHA256SUMS`.

## Quickstart

Add the package as shown under
[Add the package to your own project](#add-the-package-to-your-own-project),
then add this component to a GameObject in your scene and press Play. The URLs
are for https://haiven.gg. Ask the Haiven app owner for your public integration id and a
channel id, and register the redirect URI on the integration exactly, port
included. Use the IP literal `127.0.0.1`, not `localhost`.

```csharp
using System;
using Haiven.Sdk;
using Haiven.Sdk.Rest;
using UnityEngine;

public sealed class HaivenQuickstart : MonoBehaviour
{
    private async void Start()
    {
        // Sign in. The SDK reuses a saved credential, or binds the redirect and
        // opens Haiven's sign-in page. Call this from the main thread.
        var credential = await UnityHandoffSignIn.StartSignInHandoffAsync(
            new Uri("https://haiven.gg/connect/game"),
            new Uri("https://haiven.gg/v0/auth/handoff/exchange"),
            "your-public-integration-id",
            new Uri("http://127.0.0.1:47615/haiven/callback"));

        // One REST call.
        var rest = new RestApi(new UnityRestApiTransport(
            new Uri("https://haiven.gg/v0"),
            () => credential.AccessToken));
        var tags = await rest.GetAppsTagsAsync();
        Debug.Log($"{tags?.Count ?? 0} public tags");

        // One realtime message: queued until the session has authenticated.
        var chat = new HaivenChat();
        chat.OutgoingChanged += message => Debug.Log($"Chat send: {message.State}");
        var socket = new UnitySocket(); // main thread only; not supported in WebGL players yet
        var session = new HaivenSessionCore(socket, () => credential.AccessToken);
        chat.Attach(session);
        session.Authenticated += () => Debug.Log("Haiven realtime ready");
        await socket.ConnectAsync(new Uri("wss://haiven.gg/v0/ws"));
        session.Opened(); // sends the auth frame
        chat.Send("your-channel-id", "gg");
    }
}
```

- The loopback redirect works in the Editor and in desktop players. On mobile
  or WebGL, receive a custom-scheme or HTTPS callback with
  `HandoffDeepLinkReceiver` and call `BeginLogin` on a `HandoffCoordinator`
  instead.
- Omitting the token store uses memory for that call only, so the next launch
  signs in again. Never store the token in `PlayerPrefs`; pass the same
  `IHandoffCredentialStore` each time, backed by the platform's secure storage.
- `Authenticated` is the ready signal; an open socket is not. Sends made before
  it are queued, not lost.
- There is no refresh token. After a REST `401` or a WebSocket `auth.expired`,
  call `StartSignInHandoffAsync` again with `replace:` set to that end reason.
- Revoking signs the player out of all games, not one game.

The [Unity guide](https://docs.haiven.gg/engines/unity) covers deep links,
saving the credential, reconnecting, and recovering an expired token.

## Releases

Releases are published on this repository's
[GitHub Releases page](https://github.com/haiven-dev/haiven-sdk-unity/releases).
This repository is published from Haiven's SDK source, and Haiven's release
pipeline builds and publishes every release from that source after a
maintainer review. Nothing in this repository cuts a release: there is no
release workflow, release pull request, or tag to push here.

Files ending in `-source` are source; everything else is a ready-to-use
binary. Each release carries the package source,
`com.haiven.sdk-<version>-source.tgz`, a `DOWNLOADS.md` that says which file
to download, and their digests in `SHA256SUMS`. The release notes name the
source commit.

Versions follow [Semantic Versioning](https://semver.org/). A release is
tagged `v<version>`, and `version` in the released package's `package.json`
carries the same number; the pipeline refuses to publish a release whose
`package.json` differs from its tag. `0.0.0` is the development placeholder
and is never released. Haiven's SDK and demo repositories share one version
line: the repositories in one release carry the same version, and a release
can cover only some of them, so this repository's version numbers can skip. A
version with a pre-release suffix (`v1.2.3-rc.1`) is published as a GitHub
pre-release and is never marked Latest. Leave the package version to Haiven's
release process; a pull request here does not choose a version.

Source updates arrive as pull requests into `main`. Contributions are
welcome as pull requests here too. Haiven's maintainers carry each accepted
change into Haiven's source, so later updates keep it.

## Contributing

Contributions are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) before
opening a pull request. From the repository root, this checks the package
layout without Unity:

```sh
node validate-package.mjs
```

That check is not a substitute for opening the package in the Editor. Say
which checks you ran. Do not commit access tokens, passwords, private
endpoints, or local editor credentials.

Haiven source in this repository is licensed under the Apache License,
Version 2.0. See [LICENSE](LICENSE). Contributions are accepted under that
license, as [CONTRIBUTING.md](CONTRIBUTING.md) says.

<!-- features:start (generated by codegen/features.py; do not edit) -->

### Feature coverage

| Family | Unity |
|---|:---:|
| Envelope | ~ |
| Session lifecycle | ~ |
| Request recovery | ✅ |
| Open vocabularies | ~ |
| REST | ○ |
| Game login handoff | ○ |
| P2P sessions | ~ |
| Credential lifecycle | ~ |
| GUIDE | ~ |
| Chat | ○ |
| API surface | ~ |
| Product | ~ |
| Developer experience | ~ |

✅ shipped · `↑` inherited from the language SDK this target ships, proven only in that SDK's runner and not inside the engine · `~` partial · `—` absent · `○` not yet proven by any scenario · `⊘` not applicable. A family cell is ✅ only when every counted row is ✅, and `↑` when every counted row is ✅ or `↑`; `MAY` requirements and rows marked optional are not counted. Every row: the full Haiven SDK feature matrix.

<!-- features:end -->
