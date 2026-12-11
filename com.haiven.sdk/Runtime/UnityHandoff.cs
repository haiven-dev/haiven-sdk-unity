#nullable enable
using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Haiven.Wire;

namespace Haiven.Sdk
{
    public sealed class UnityHandoffBrowser : IHandoffBrowser
    {
        public void Open(Uri uri) => Application.OpenURL(uri.AbsoluteUri);
    }

    public sealed class UnityHandoffDispatcher : IHandoffDispatcher
    {
        private readonly SynchronizationContext context;

        public UnityHandoffDispatcher()
        {
            context = SynchronizationContext.Current
                ?? throw new HaivenSdkException(
                    SdkErrorCode.MainThreadRequired,
                    "Create UnityHandoffDispatcher on Unity's main thread.");
        }

        public Task RunAsync(Action action, CancellationToken cancellationToken)
        {
            if (SynchronizationContext.Current == context)
            {
                cancellationToken.ThrowIfCancellationRequested();
                action();
                return Task.CompletedTask;
            }

            var completion = new TaskCompletionSource<bool>();
            context.Post(_ =>
            {
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    action();
                    completion.SetResult(true);
                }
                catch (Exception error)
                {
                    completion.SetException(error);
                }
            }, null);
            return completion.Task;
        }
    }

    public sealed class UnityHandoffHttpTransport : IHandoffHttpTransport
    {
        public async Task<HandoffExchangeResponse> ExchangeAsync(
            Uri exchangeUri,
            HandoffExchangeRequest exchange,
            CancellationToken cancellationToken)
        {
            using (var request = new UnityWebRequest(exchangeUri.AbsoluteUri, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(exchange.ToFormBody()));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/x-www-form-urlencoded");
                request.SetRequestHeader("Accept", "application/json");

                var completion = new TaskCompletionSource<bool>();
                var operation = request.SendWebRequest();
                operation.completed += _ => completion.TrySetResult(true);
                if (operation.isDone) completion.TrySetResult(true);
                using (cancellationToken.Register(request.Abort))
                    await completion.Task;
                cancellationToken.ThrowIfCancellationRequested();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    // A refusal keeps its REST code and guidance as the cause, so the
                    // handoff error says what to fix (a redirect not registered, say).
                    var refusal = request.responseCode > 0
                        ? new HaivenRestException(
                            checked((int)request.responseCode),
                            string.IsNullOrEmpty(request.downloadHandler.text) ? null : request.downloadHandler.text)
                        : null;
                    if (refusal is null)
                        throw new HandoffException("Handoff exchange failed: " + request.error, SdkErrorCode.TransportUnreachable);
                    throw new HandoffException(
                        "Handoff exchange failed with HTTP " + request.responseCode + ": " + request.error, refusal);
                }

                return HandoffExchangeResponse.ParseJson(request.downloadHandler.text);
            }
        }
    }

    /// <summary>
    /// Desktop sign-in for a Unity game. Pass the sign-in page, the exchange
    /// URL, the integration id, and an <c>http://127.0.0.1</c> or
    /// <c>http://[::1]</c> redirect, or a <see cref="HaivenConfig"/> from
    /// <see cref="HaivenUnityConfig.Load"/>. Call it from the main thread.
    /// </summary>
    /// <remarks>
    /// A fresh store is memory-only and cannot resume the next launch. Pass
    /// the same <see cref="IHandoffCredentialStore"/> to keep a saved
    /// credential. A custom scheme or WebGL HTTPS callback uses
    /// <see cref="HandoffDeepLinkReceiver"/> instead of this helper.
    /// </remarks>
    public static class UnityHandoffSignIn
    {
        public static Task<HandoffCredential> StartSignInHandoffAsync(
            Uri entryUri,
            Uri exchangeUri,
            string integrationId,
            Uri redirectUri,
            IHandoffTokenStore? tokens = null,
            CancellationToken cancellationToken = default,
            HandoffCredentialEndReason? replace = null) =>
            HandoffSignIn.StartAsync(
                new HandoffOptions(entryUri, exchangeUri, integrationId, redirectUri),
                new UnityHandoffBrowser(),
                new UnityHandoffHttpTransport(),
                new UnityHandoffDispatcher(),
                tokens,
                cancellationToken,
                replace: replace);

        public static Task<HandoffCredential> StartSignInHandoffAsync(
            HaivenConfig config,
            IHandoffTokenStore? tokens = null,
            CancellationToken cancellationToken = default,
            HandoffCredentialEndReason? replace = null)
        {
            if (config is null) throw new ArgumentNullException(nameof(config));
            return HandoffSignIn.StartAsync(
                config.CreateHandoffOptions(),
                new UnityHandoffBrowser(),
                new UnityHandoffHttpTransport(),
                new UnityHandoffDispatcher(),
                tokens,
                cancellationToken,
                replace: replace);
        }
    }

    public sealed class HandoffDeepLinkReceiver : MonoBehaviour
    {
        private HandoffCoordinator? coordinator;

        public void Configure(HandoffCoordinator value) =>
            coordinator = value ?? throw new ArgumentNullException(nameof(value));

        public void Receive(string callbackUri)
        {
            if (coordinator is null)
                throw new InvalidOperationException("Configure the handoff coordinator before receiving a callback.");
            if (!Uri.TryCreate(callbackUri, UriKind.Absolute, out var uri))
                throw new HandoffException("The handoff callback URI is invalid.");
            _ = coordinator.HandleCallbackAsync(uri);
        }

        private void OnEnable() => Application.deepLinkActivated += Receive;
        private void OnDisable() => Application.deepLinkActivated -= Receive;
    }
}
