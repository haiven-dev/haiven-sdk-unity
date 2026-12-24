# Haiven SDK for Unity

`com.haiven.sdk` — the Haiven client SDK as a UPM package.

## License

Copyright 2026 Haiven. Haiven's source code in this package is licensed under
the Apache License, Version 2.0 (SPDX `Apache-2.0`). The terms are in
[`LICENSE`](LICENSE). The same text is at the repository root and covers the
host project and the other files in this repository.

Source files do not carry per-file license headers. `LICENSE` covers every
file in the package. Most of `Runtime/Core` is generated or copied from the
Haiven SDK source, and a header added only here would be lost the next time
that code is copied in.

This package does not contain Unity Technologies source code. It is Haiven
code that calls Unity APIs. Unity editor assemblies and `com.unity.*` package
source are not redistributed here.

<!-- generated:handcoding -->

## Hand-code Haiven features

**Unity:** [Set up and sign in](https://docs.haiven.gg/engines/unity) · [Chat](https://docs.haiven.gg/engines/unity/chat) · [Message of the Day](https://docs.haiven.gg/engines/unity/motd) · [Entitlements](https://docs.haiven.gg/engines/unity/entitlements) · [Realtime and sessions](https://docs.haiven.gg/engines/unity/realtime) · [Analytics and telemetry](https://docs.haiven.gg/engines/unity/analytics) · [Account linking and credentials](https://docs.haiven.gg/engines/unity/identity) · [Rewards](https://docs.haiven.gg/engines/unity/rewards) · [Player access](https://docs.haiven.gg/engines/unity/player-access)

<!-- /generated:handcoding -->

## Installing

In Unity, open **Window → Package Manager** and select
**Install package from git URL** (called **Add package from git URL** in older
editors) from the **+** menu. Paste this URL and select **Install** or **Add**.

```text
https://github.com/haiven-dev/haiven-sdk-unity.git?path=/com.haiven.sdk#v0.1.0-preview.3
```

Commit `Packages/manifest.json` and `Packages/packages-lock.json` together.
The [Unity guide](https://docs.haiven.gg/engines/unity) also covers sign-in,
REST, realtime, and chat.

The package manifest declares Unity `2022.3` as its minimum. Public-Alpha
evidence qualifies only Unity `2022.3.62f2` with its matching WebGL module;
other patches, newer editors, and older editors are unqualified until the
release record names passing evidence.

The package is self-contained: `Runtime/Core` carries the current portable C#
core as generated source, including `BuiltInJsonCodec`. No managed DLL or NuGet
restore is required for the default install.

For `AnalyticsBatcher`, add `UnityAnalyticsScheduler` to a long-lived game
object and pass it as the batcher's `scheduler`. The batcher queues and sends
nothing until the host sets `AnalyticsBatcherOptions.Consent` or calls
`SetConsent` with `TelemetryConsent.Essential` (only `sdk.health` and
`game.launch`, with no session id) or, after the player opts in,
`TelemetryConsent.Extended`. Extended batches go through the batcher's `api`,
which may attach the signed-in player's bearer; Essential batches go through
its `anonymousApi`, a `RestApi` over a `UnityRestApiTransport` with no token
source. Without an `anonymousApi`, Essential queues and sends nothing. It uses ordinary tasks in the
editor and desktop/mobile players, and Unity coroutines in a WebGL player so
enqueue, flush, retry delays, and diagnostics do not depend on a thread pool.

`UnityRestApiTransport`, `HaivenIdentity`, and `UnityIdentityModal` provide a
validated MOTD/account-method starter modal over the generated REST and realtime
contracts. Linking is disabled unless the game injects an
`IIdentityLinkBrowserContext` that performs popup creation, POST, cookie
handling, and redirect in the same browser context. The package intentionally
does not claim a system-browser `OpenURL` call is that adapter; live provider
linking remains host integration work. Authenticated Unity REST requests refuse
redirects instead of forwarding a bearer outside the validated origin.

## Game-owned chat and rewards UI

`IHaivenChatView` and `IHaivenRewardsView` are deliberately renderer-neutral.
They let a game bind Haiven data to uGUI, UI Toolkit, or its own presentation
layer without depending on a demo controller, scene, or prefab. The Boss Room
demo is the first adapter: its existing `HaivenBossRoomView` implements both
contracts, so existing subclasses remain source-compatible.

`HaivenDrawerState` owns only the behavior shared by those renderers: open vs.
closed and whether the SDK-provided handle is visible. Create one state object
per independently controlled surface, apply `Current` when binding, and listen
to `Changed` after that. Keeping drawer state separate from chat/rewards content
means a host can replace the handle with its own hotkey or navigation without
reimplementing the data-facing contracts.

## Choosing a socket

The SDK takes an `IHaivenSocket` rather than opening one. Unity's supported
targets do not agree that sockets exist, so this is the one thing a host has to
supply:

| target | implementation |
|---|---|
| WebGL player | `WebGlSocket` — the browser's WebSocket, over the bundled `.jslib` |
| desktop / mobile IL2CPP, and the editor | `UnitySocket` — `System.Net.WebSockets`, events on the main thread |

`UnitySocket` delivers `Received` and `Closed` on Unity's main thread by
default, so a chat handler can touch the scene directly. The underlying
`SystemNetSocket` receives on a background thread, and a handler that touched
the scene from there would throw. Create it on the main thread (in `Awake`,
`Start` or a coroutine); created anywhere else it throws instead of silently
delivering off-thread. Events are posted, so they arrive in order on a later
frame. A host that marshals for itself can opt out with
`new UnitySocket(HaivenDispatch.Direct)`.

```csharp
var socket = new UnitySocket();            // on the main thread
socket.Received += frame => chatLog.text += frame;   // safe: main thread
await socket.ConnectAsync(new Uri(realtimeUrl));
```

`WebGlSocket` compiles only under `UNITY_WEBGL && !UNITY_EDITOR`. The editor is
excluded on purpose: it runs Mono against the desktop socket stack even when the
build target is WebGL, so including it there would exercise the one path that is
never shipped.

## Game login handoff

Desktop sign-in is one call. It reuses a saved credential when `tokens` still
holds a valid one, and otherwise binds the loopback redirect, opens Haiven's
sign-in page, and returns the opaque access token plus its absolute expiry.
Call it from Unity's main thread. Register the full redirect, port included.
Use `127.0.0.1` or `[::1]`, never `localhost`.

```csharp
var credential = await UnityHandoffSignIn.StartSignInHandoffAsync(
    new Uri("https://haiven.gg/connect/game"),
    new Uri("https://haiven.gg/v0/auth/handoff/exchange"),
    "your-public-integration-id",
    new Uri("http://127.0.0.1:47615/haiven/callback"),
    tokens);
```

Omit `tokens` and the call uses a new memory store, so the next launch signs
in again. A shipped game passes the same `IHandoffCredentialStore` each time,
backed by the platform's secure credential store. Do not put the bearer in
`PlayerPrefs`. A durable credential has a null `ExpiresAt`. Revoking signs the
player out of all games, not one game. The handoff has no client secret and
returns no refresh token. On metadata expiry, REST `401`, WebSocket
`auth.expired`, a `1008 credential_revoked` close (`CredentialRevoked`), or a
handshake refused with `1008 unauthorized` (`CredentialRefused`), call
`StartSignInHandoffAsync` again with `replace:` set to that reason. It clears
the saved credential before binding the callback port, then opens a fresh
handoff. A busy port still leaves that credential cleared. It never uses the
web refresh route.

A busy port throws `HandoffException` before the browser opens. A `localhost`
redirect throws `HandoffException` with code `redirect_uri_localhost`. Bound
the wait with a cancellation token. Not available on WebGL, which has no
sockets. The Boss Room demo uses this path (`demos/bossroom`, "Sign in with
Haiven").

### Custom scheme and WebGL

A custom scheme or a WebGL HTTPS callback still uses `HandoffCoordinator`.
The game owns the deep-link delivery. `HandoffDeepLinkReceiver` subscribes to
`Application.deepLinkActivated`; if the game was launched from a deep link,
also pass the initial callback URL to `receiver.Receive(...)`. For WebGL,
deliver the configured web callback the same way from the host page.

```csharp
var tokens = new MemoryHandoffTokenStore();
var coordinator = new HandoffCoordinator(
    new HandoffOptions(
        new Uri("https://haiven.gg/connect/game"),
        new Uri("https://haiven.gg/v0/auth/handoff/exchange"),
        "your-public-integration-id",
        new Uri("your-game://haiven/callback")),
    new UnityHandoffBrowser(),
    new MemoryHandoffTransactionStore(),
    tokens,
    new UnityHandoffHttpTransport(),
    new UnityHandoffDispatcher());

var receiver = gameObject.AddComponent<HandoffDeepLinkReceiver>();
receiver.Configure(coordinator);
coordinator.Completed += credential => StartGameSession(
    credential.AccessToken,
    credential.ExpiresAt);
coordinator.Failed += error => ShowLoginError(error.Message);
if (coordinator.Resume() is null) coordinator.BeginLogin();
```

Create `UnityHandoffDispatcher` on Unity's main thread. Subscribe to
`Completed` before `Resume()`, because a reused credential raises `Completed`
before `Resume()` returns. `UnityHandoffHttpTransport` uses an explicit form
body and `UnityWebRequest`, so the exchange does not depend on `HttpClient`,
threads, or a native socket stack. The included transaction store is
memory-only: the verifier is one-use, is removed before exchange, and expires
locally after 15 minutes.

## Configuration and error guidance

Put the `haiven.json` file Studio's config download gives you at
`Assets/Resources/haiven.json`, then load it with `HaivenUnityConfig.Load()`.
It is checked at once, with no network request, and every URL comes from the
config you download in Studio at https://haiven.gg unless `api_base_url` overrides it:

```csharp
var config = HaivenUnityConfig.Load();           // Assets/Resources/haiven.json
var credential = await UnityHandoffSignIn.StartSignInHandoffAsync(config);
await socket.ConnectAsync(config.RealtimeUri);
var rest = new UnityRestApiTransport(config.RestUri, () => token) { Environment = config.Environment };
var session = new HaivenSessionCore(socket, () => token) { Environment = config.Environment };
```

A problem throws `HaivenSdkException` with an SDK error code, such as
`config_missing_integration_id` or `redirect_uri_localhost`. The package
raises two codes of its own the same way: `main_thread_required` when
`UnitySocket` or `UnityHandoffDispatcher` is created off Unity's main thread,
and `realtime_opened_before_connect` when a session is opened on a
`UnitySocket` before `ConnectAsync` has completed. Its message is the log line
`haiven[<code>]: <message> | next: <next step> | <docs URL>`, so the console
already says what to do, and errors the package logs itself use the same line.

Every error the SDK hands a game carries `Guidance`: a stable `Id`, a
`NextStep`, a `DocsUrl`, and an `Action` (`fix-config`, `sign-in-again`,
`retry`, `report` or `wait`, the `ErrorGuidanceAction` constants).
`HaivenRestException.Guidance` covers the error code, or the HTTP status when
there is no body, and `HaivenRestException.Reason` is the refusal's additive
reason when the server sent one. A frame with an `Error` has
`ServerFrame.Guidance`, a session closed with a reason has
`HaivenSessionCore.CloseGuidance`, and `HandoffException` has `Code` (an
`SdkErrorCode`, or null when none names the failure) and `Guidance`. A code
this build does not know keeps its value, gets the `unknown-code` guidance,
and reports `false` from `HaivenRestException.IsCodeRecognised` or
`ServerFrame.IsErrorRecognised`. `ErrorGuidance.For(surface, code[, reason])` looks one up
directly, and `ErrorGuidance.Describe` formats the log line
`haiven[<code>]: <message> | next: <next step> | <docs URL>`. Branch on the
code or the guidance id, never on the wording.

`DocsUrl` is in the configured environment's docs wherever the SDK knows that
environment: `HaivenConfig`'s own errors, and every `HandoffException` (or
refusal) `UnityHandoffSignIn.StartSignInHandoffAsync(config)` raises,
including the exchange transport's. A custom-scheme `HandoffCoordinator`
built from `config.CreateHandoffOptions()` does the same. Set `Environment` from
`config.Environment` on `UnityRestApiTransport` and `HaivenSessionCore`, as
above, for REST refusals and for realtime frames and closes; without it they
link to the docs at https://docs.haiven.gg.

## JSON: built in, or System.Text.Json by opt-in

The SDK carries its own JSON reader and writer, and every wire type has a
generated read and write method, so the package needs no JSON library and
IL2CPP never has to preserve members for a reflective serializer. That is the
default; there is nothing to configure.

System.Text.Json is a source-checkout-only opt-in, not part of the published
package. Run `python3 scripts/vendor-unity.py --system-text-json` to stage the
pinned NuGet closure restored from
`Haiven.Sdk.Core.SystemTextJson.csproj` into a local package, then add
`HAIVEN_SDK_SYSTEM_TEXT_JSON` to **Player Settings > Scripting Define Symbols**.
The constrained `Haiven.Sdk.SystemTextJson.Unity` assembly then compiles the
vendored adapter source and selects that codec before the first scene loads.
That command also writes exact third-party notices. A git-URL install
continues to use the dependency-free built-in codec because it contains no DLLs.

**`UnityEngine.JsonUtility` is still not a safe reader here, and the reason is
protocol-level.** The two outbound frame shapes are told apart by the *presence*
of `success`, not its value. `JsonUtility` is documented to map an absent field
to the type's default, and `bool` defaults to `false` — which would make every
server-initiated event read as a *failed reply*. The built-in reader keeps
"absent" and "null" distinct, which is the property the SDK needs.

## P2P sessions

`HaivenP2PSession` in `Runtime/Core` creates and joins Haiven's P2P sessions,
signals over the game socket, resumes after a dropped socket and checks the
roster. That source ships in this package.

Create and join in this order:

1. Build the controller over the game's REST API, built with the environment
   id from Studio (`new RestApi(transport, null, config.IntegrationId)`).
2. Create the game socket's `HaivenSessionCore` and `Attach` it. Attaching
   before `Opened()` is simplest; attaching after it authenticated works too.
3. Connect the socket and call `session.Opened()`, with the game credential
   from the sign-in handoff.
4. Create or join. The call waits for `session.Authenticated` itself, up to
   `AuthenticationTimeout`, so make it right after `Opened()`.
5. Call `Tick()` every frame.
6. After a reconnect, attach the new socket's session the same way: the
   participation resumes on it.

```csharp
using System;
using System.Threading.Tasks;
using Haiven.Sdk;
using Haiven.Sdk.Rest;
using UnityEngine;

public sealed class HaivenP2PExample : MonoBehaviour
{
    private HaivenP2PSession p2p;

    // The example opens the game socket, so it closes it: HaivenP2PSession.Dispose
    // releases only its own subscriptions, never a socket the game attached.
    private UnitySocket socket;
    private HaivenSessionCore session;

    // rest: new RestApi(transport, null, config.IntegrationId), so it names the game;
    // realtime: config.RealtimeUri; gameCredential: from the sign-in handoff.
    public async Task<HaivenSessionAdmission> HostAsync(RestApi rest, Uri realtime, Func<string> gameCredential)
    {
        StartController(rest);
        p2p.Ended += (reason, code) => Debug.Log($"Haiven P2P session ended: {reason} {code}");
        await ConnectGameSocketAsync(realtime, gameCredential);
        var room = await p2p.CreateAsync(new HaivenSessionCreateOptions(maxMembers: 4));
        // Hand p2p.Signaling and p2p.IceOptions to the transport, and set p2p.Peers.
        return room;
    }

    public async Task<HaivenSessionAdmission> JoinAsync(RestApi rest, Uri realtime, Func<string> gameCredential, string sessionId)
    {
        StartController(rest);
        await ConnectGameSocketAsync(realtime, gameCredential);
        return await p2p.JoinAsync(sessionId);
    }

    private void StartController(RestApi rest)
    {
        p2p?.Dispose();
        CloseGameSocket();
        p2p = new HaivenP2PSession(new HaivenSessionsClient(rest));
    }

    // Run it again with a new socket after a disconnect: attaching it resumes the session.
    private async Task ConnectGameSocketAsync(Uri realtime, Func<string> gameCredential)
    {
        var next = new UnitySocket();
        var nextSession = new HaivenSessionCore(next, gameCredential);
        p2p.Attach(nextSession);
        CloseGameSocket();         // the socket it replaced
        socket = next;
        session = nextSession;
        try
        {
            await next.ConnectAsync(realtime);
        }
        catch
        {
            if (socket == next) CloseGameSocket();
            throw;
        }
        // Sends the first-frame authentication. CreateAsync and JoinAsync wait for
        // session.Authenticated, up to p2p.AuthenticationTimeout, and throw if the
        // socket is refused, closes, or has not signed in by then.
        nextSession.Opened();
    }

    private void CloseGameSocket()
    {
        session?.Dispose();
        socket?.Dispose();         // ends the connection and its receive loop
        session = null;
        socket = null;
    }

    private void Update() => p2p?.Tick();

    private void OnDestroy()
    {
        p2p?.Dispose();
        CloseGameSocket();
    }
}
```

- **`CreateAsync` and `JoinAsync` wait for sign-in.** The server binds the
  participation to the `connectionId` in `auth.success`, so on an attached
  socket that is still authenticating both calls wait for `Authenticated`, up
  to `AuthenticationTimeout` (30 seconds by default) or until their
  `CancellationToken` is cancelled, before they send anything. The example
  relies on that wait. A wait of your own on `Authenticated` has no deadline
  unless you give it one: the controller's timeout starts only when
  `CreateAsync` or `JoinAsync` is called.
- **`haiven: the game socket has not authenticated`** is the
  `InvalidOperationException` they throw instead: at once with no socket
  attached, otherwise when the wait times out, the server refuses the
  credential, or the socket closes. The message names the cause and what to
  call first.
  `p2p.Channel?.IsOpen` is true once admission can start. Passing the
  `connectionId` to `Attach` still works but is no longer needed.

The Unity package adds the data transport:

- **`UnityWebRtcPeerTransport`** (`Runtime/WebRtc`, assembly
  `Haiven.Sdk.WebRtc`) implements `IHaivenPeerTransport` on `com.unity.webrtc`
  3.0.0, which the package lists as a dependency, so installing the SDK
  installs it. The assembly excludes WebGL, which has no WebRTC runtime here;
  a WebGL build keeps the WebSocket SDK only.
- **The Netcode for GameObjects sample** (Package Manager > Haiven SDK >
  Samples > *Netcode for GameObjects transport*) adds `HaivenNetworkTransport`
  and `HaivenNetcodeSession`, which run NGO over a session. It targets NGO 2.4,
  which needs Unity 6. The package itself does not depend on NGO; the imported
  sample is the game's own code. `make check-unity-netcode-sample` imports it
  into a throwaway project and compiles it.

The transport's PlayMode tests run two real connections in one process. The
direct cases (`Tests/WebRtc`, assembly `Haiven.Sdk.Tests.WebRtc`) run in the
engine harness in `../ci/run.py`. The relay and send-queue cases
(`Tests/WebRtcRelay`, assembly `Haiven.Sdk.WebRtc.RelayTests`) need a TURN
server with a REST shared secret, `HAIVEN_TEST_TURN_URL` and
`HAIVEN_TEST_TURN_SECRET`, and are ignored without them, so the harness, which
fails on an ignored test, does not select that assembly.

## Remaining engine evidence

The engine harness in `../host` runs package EditMode and PlayMode tests, builds
a High-stripping IL2CPP WebGL player, and requires real browser round trips for
the `.jslib`, handoff, and analytics paths. Static validation remains useful but
is not a substitute for that harness. The EditMode suite reads the shared
`gaming-client/v0` corpus and replays every unwaived scenario through the exact
package source compiled by Unity.

The prior aggregate tip passed the combined zero-mandatory-DLL package under
Unity 2022.3.62f2 in the source repository's CI,
but that run predates the shared client-corpus test. Three release claims remain
narrower than the current source evidence:

1. **The exact supported editor.** Release evidence for this aggregate must
   come from a successful same-repository pull-request run on the pinned Unity
   2022.3.62f2 runner; that CI run proves only the older subset at its own
   tip. The repository ruleset does not currently require this workflow.
2. **`link.xml`.** Removal experiment done (the source repository's `unity-editor.yml` CI):
   the stripped WebGL smoke passes without it. The smoke did not exercise typed
   payload decoding; see the scope recorded in `Runtime/link.xml`.
3. **The optional System.Text.Json codec under IL2CPP.** The built-in codec uses
   no reflection and runs in the WebGL harness. The local System.Text.Json
   adapter path is compiled outside Unity but has not run in a player build.
