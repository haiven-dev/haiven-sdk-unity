# Netcode for GameObjects over Haiven P2P sessions

Netcode for GameObjects (NGO) 2.4 over a Haiven P2P session: one WebRTC
connection between the host and each guest, signaled through the Haiven game
socket. Needs Unity 6 and `com.unity.netcode.gameobjects` 2.4. Not for WebGL.

- `HaivenNetworkTransport` is the NGO `NetworkTransport`. NGO client ids map
  to Haiven user ids; read one with `GetUserId(clientId)`.
- Peer attempts run in the SDK core's `HaivenPeerConnections`. The sample keeps NGO ids, delivery mapping and framing; offer/answer exchange, the 64-candidate cap and the 20-second timeout are shared with other .NET hosts.
- `HaivenNetcodeSession` sits next to the `NetworkManager`, creates or joins a
  session through `HaivenP2PSession`, sets the transport up and starts NGO.

```csharp example=symbols
var p2p = networkManager.gameObject.AddComponent<HaivenNetcodeSession>();
p2p.Configure(new HaivenSessionsClient(restTransport, config.IntegrationId)); // the environment id
p2p.Ended += (reason, code) => ShowMenu();

// A new socket and its session; again with each new socket after a reconnect.
p2p.Attach(session);
await socket.ConnectAsync(config.RealtimeUri);
session.Opened();      // sends the first-frame authentication

// Each waits for session.Authenticated, up to 30 seconds, before it sends anything.
await p2p.HostAsync(new HaivenSessionCreateOptions(maxMembers: 4));
// or, on another player:
await p2p.JoinAsync(sessionId);
```

The game socket must be opened with the game credential. `HostAsync` and
`JoinAsync` wait, up to 30 seconds, for that socket to authenticate, and throw
`InvalidOperationException` naming the cause if it does not, or at once when
no socket is attached. The example relies on that wait: one of your own on
`session.Authenticated` has no deadline unless you give it one, because the
30 seconds start only when `HostAsync` or `JoinAsync` is called. `Attach`
works before or after it authenticates. The
full order, with `Tick`, is in the package README's P2P section.
When the session ends
(the host closed it, the player was removed, or the socket did not come back
within 30 seconds), NGO is shut down and `Ended` says why.

This is sample code: once imported it is the game's copy, and package updates
do not change it.
