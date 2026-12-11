using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Haiven.Sdk.Json;
using NUnit.Framework;

namespace Haiven.Sdk.Tests
{
    /// <summary>
    /// Runs the shared gaming-client/v0 scripted-server corpus inside Unity's
    /// EditMode runner against the exact package source Unity compiles. A
    /// <c>configure</c> step constructs a HaivenConfig, and an
    /// <c>expect_guidance</c> step reads the guidance on the latest error handed
    /// over for a surface and code (SDK-GUIDE).
    /// </summary>
    public class ClientConformanceTests
    {
        private const string Runner = "unity-editor";
        private const string Profile = "gaming/unity";

        [Test] public void AuthFramesIdentifyTheInstalledUnityPackage()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(HaivenSessionCore).Assembly);
            Assert.That(package, Is.Not.Null);

            var socket = new RecordingSocket();
            var currentToken = "first-token";
            using (var session = new HaivenSessionCore(socket, () => currentToken))
            {
                session.Opened();
                socket.Receive("{\"type\":\"auth.success\",\"requestId\":\"\",\"success\":true}");
                currentToken = "replacement-token";
                socket.Receive("{\"type\":\"auth.expired\",\"requestId\":\"\",\"success\":false,\"error\":\"expired_token\"}");
            }

            Assert.That(socket.Sent, Has.Count.EqualTo(2));
            var tokens = new[] { "first-token", "replacement-token" };
            for (var i = 0; i < tokens.Length; i++)
            {
                var frame = HaivenJson.Default.Parse(socket.Sent[i]);
                Assert.That(String(Property(frame, "type")), Is.EqualTo("auth"));
                var payload = Property(frame, "payload");
                Assert.That(String(Property(payload, "token")), Is.EqualTo(tokens[i]));
                var sdk = Property(payload, "sdk");
                Assert.That(String(Property(sdk, "name")), Is.EqualTo("haiven-unity"));
                Assert.That(String(Property(sdk, "version")), Is.EqualTo(package.version));
                Assert.That(String(Property(sdk, "platform")), Is.EqualTo("unity"));
            }
        }

        [Test] public void GamingClientCorpusPasses()
        {
            var path = Environment.GetEnvironmentVariable("HAIVEN_CLIENT_SUITE");
            if (string.IsNullOrEmpty(path))
            {
                throw new InvalidOperationException("HAIVEN_CLIENT_SUITE must name the generated corpus");
            }
            if (!File.Exists(path)) throw new FileNotFoundException("client corpus does not exist", path);

            var suite = HaivenJson.Default.Parse(File.ReadAllText(path));
            var lifecycle = String(Property(suite, "lifecycle"));
            var scenarios = new List<IHaivenJsonNode>(Property(suite, "scenarios").EnumerateArray());
            var failures = new List<string>();
            var ran = 0;
            var waived = 0;

            foreach (var scenario in scenarios)
            {
                var id = String(Property(scenario, "id"));
                var waivers = Property(scenario, "waivers");
                if (HasProperty(waivers, Runner) || HasProperty(waivers, Profile) || HasProperty(waivers, lifecycle))
                {
                    waived++;
                    continue;
                }

                ran++;
                var failure = RunScenario(scenario);
                if (failure != null) failures.Add(id + ": " + failure);
            }

            if (ran == 0) throw new InvalidOperationException("the suite has no scenario this runner can run");
            if (ran + waived != scenarios.Count)
            {
                throw new InvalidOperationException("client corpus accounting did not cover every scenario");
            }
            if (failures.Count != 0) throw new InvalidOperationException(string.Join("\n", failures));

            var results = Environment.GetEnvironmentVariable("HAIVEN_UNITY_RESULTS");
            if (string.IsNullOrEmpty(results))
            {
                throw new InvalidOperationException("HAIVEN_UNITY_RESULTS must name the engine artifact directory");
            }
            Directory.CreateDirectory(results);
            File.WriteAllText(
                Path.Combine(results, "client-conformance.json"),
                "{\"ran\":" + ran + ",\"waived\":" + waived + ",\"total\":" + scenarios.Count + "}\n");
            Console.WriteLine(
                "HAIVEN_TEST_PASS client " + ran + " of " + scenarios.Count + " scenario(s); " + waived + " waived");
        }

        /// <summary>
        /// The credentials a scenario names, by the token the runner gives the session:
        /// the one its first socket starts with, and the one a new handoff returns.
        /// </summary>
        private static readonly Dictionary<string, string> Credentials = new Dictionary<string, string>
        {
            { "original", "scripted-token" },
            { "handedOff", "handed-off-token" },
        };

        private static string RunScenario(IHaivenJsonNode scenario)
        {
            var token = Credentials["original"];
            var counter = 0;
            var delivered = new List<ServerFrame>();
            // What the sessions asked of the credential owner, in order.
            var asked = new List<HaivenCredentialAction>();
            var answered = 0;
            var sessions = new List<HaivenSessionCore>();
            RecordingSocket socket = null;
            HaivenSessionCore session = null;
            // The latest error handed over per surface, for expect_guidance.
            HaivenRestException latestRest = null;
            HaivenSdkException latestSdk = null;
            string lastClose = null;
            Action connect = () =>
            {
                socket = new RecordingSocket();
                session = new HaivenSessionCore(socket, () => token, () => "rq-" + ++counter);
                session.FrameReceived += received => delivered.Add(received.Frame);
                session.CredentialActionRequired += asked.Add;
                session.Closed += (code, reason) => lastClose = code + ":" + reason;
                sessions.Add(session);
            };

            connect();
            try
            {
                var bound = new Dictionary<string, string>();
                var read = 0;
                var seen = 0;
                var index = 0;

                foreach (var step in Property(scenario, "steps").EnumerateArray())
                {
                    index++;
                    var verb = String(Property(step, "do"));
                    var at = "step " + index + " (" + verb + ")";
                    switch (verb)
                    {
                        case "open":
                            session.Opened();
                            break;
                        case "call":
                            IHaivenJsonNode payload;
                            session.Send(
                                String(Property(step, "type")),
                                step.TryGetProperty("payload", out payload) ? Resolve(payload, bound) : null);
                            break;
                        case "serve":
                            socket.Receive(Resolve(Property(step, "frame"), bound).ToJson());
                            break;
                        case "expectSent":
                            if (read >= socket.Sent.Count)
                            {
                                return at + ": expected a " + String(Property(step, "type")) + " and nothing was written";
                            }

                            var sent = HaivenJson.Default.Parse(socket.Sent[read++]);
                            var actualType = String(Property(sent, "type"));
                            var expectedType = String(Property(step, "type"));
                            if (actualType != expectedType) return at + ": wrote " + actualType;
                            var requestId = String(Property(sent, "requestId"));
                            IHaivenJsonNode bind;
                            if (step.TryGetProperty("bind", out bind)) bound[String(bind)] = requestId;
                            IHaivenJsonNode same;
                            if (step.TryGetProperty("same", out same))
                            {
                                var alias = String(same);
                                string expected;
                                if (!bound.TryGetValue(alias, out expected) || expected != requestId)
                                {
                                    return at + ": wrote " + requestId + ", not " + alias;
                                }
                            }
                            IHaivenJsonNode credentialName;
                            if (step.TryGetProperty("credential", out credentialName))
                            {
                                var name = String(credentialName);
                                string expectedToken;
                                if (!Credentials.TryGetValue(name, out expectedToken))
                                {
                                    return at + ": unknown credential " + name;
                                }
                                IHaivenJsonNode offeredNode;
                                var offered = sent.TryGetProperty("payload", out offeredNode)
                                    && offeredNode.TryGetProperty("token", out var tokenNode)
                                    && tokenNode.Kind == HaivenJsonKind.String
                                        ? tokenNode.GetString()
                                        : "(none)";
                                if (offered != expectedToken)
                                {
                                    return at + ": offered " + offered + ", not the " + name + " credential";
                                }
                            }
                            break;
                        case "expectQuiet":
                            if (read < socket.Sent.Count) return at + ": also wrote " + socket.Sent[read];
                            break;
                        case "expectState":
                            var state = session.State.ToString().ToLowerInvariant();
                            if (state != String(Property(step, "state"))) return at + ": is " + state;
                            break;
                        case "expectDelivered":
                            var type = String(Property(step, "type"));
                            var found = seen;
                            while (found < delivered.Count && delivered[found].Type != type) found++;
                            if (found == delivered.Count) return at + ": no " + type + " was handed to the caller";
                            var frame = delivered[found];
                            seen = found + 1;
                            IHaivenJsonNode error;
                            if (step.TryGetProperty("error", out error) && frame.Error != String(error))
                            {
                                return at + ": error " + frame.Error;
                            }
                            break;
                        case "close":
                            socket.Finish(Int(Property(step, "code")), String(Property(step, "reason")));
                            break;
                        case "reconnect":
                            var credential = String(Property(step, "credential"));
                            if (credential == "handedOff") token = Credentials["handedOff"];
                            else if (credential != "kept") return at + ": unknown credential " + credential;
                            session.Close();
                            connect();
                            read = 0;
                            break;
                        case "rest":
                        {
                            // UnityRestApiTransport reports a non-2xx response as
                            // HaivenRestException(status, body), and the exception reads the
                            // error body itself. It asks the credential owner nothing: the
                            // suite waives the credential scenarios that expect it to.
                            var status = Int(Property(step, "status"));
                            if (status < 400) break;
                            IHaivenJsonNode restCode;
                            var body = step.TryGetProperty("code", out restCode)
                                ? HaivenJson.Default.Write(writer =>
                                {
                                    writer.WriteStartObject();
                                    writer.WritePropertyName("code");
                                    writer.WriteString(String(restCode));
                                    writer.WritePropertyName("message");
                                    writer.WriteString("scripted");
                                    writer.WriteEndObject();
                                })
                                : null;
                            latestRest = new HaivenRestException(status, body, "haiven: REST request failed with HTTP " + status + ".");
                            break;
                        }
                        case "configure":
                        {
                            IHaivenJsonNode config;
                            if (!step.TryGetProperty("config", out config)) config = HaivenJson.Default.Parse("{}");
                            Func<string, string> key = field =>
                            {
                                IHaivenJsonNode value;
                                return config.TryGetProperty(field, out value) ? String(value) : null;
                            };
                            HaivenConfig configured = null;
                            try
                            {
                                // HaivenConfig makes no network request: it has nothing to make one with.
                                configured = new HaivenConfig(
                                    key("integration_id"),
                                    key("environment"),
                                    key("redirect_uri"),
                                    apiBaseUrl: key("api_base_url"));
                            }
                            catch (HaivenSdkException refused)
                            {
                                latestSdk = refused;
                            }

                            IHaivenJsonNode expectedError;
                            if (step.TryGetProperty("error", out expectedError))
                            {
                                if (configured != null) return at + ": construction did not fail";
                                if (latestSdk.Code.Value != String(expectedError)) return at + ": failed with " + latestSdk.Code.Value;
                                break;
                            }

                            if (configured == null) return at + ": construction failed with " + (latestSdk == null ? "?" : latestSdk.Code.Value);
                            IHaivenJsonNode urls;
                            if (step.TryGetProperty("urls", out urls))
                            {
                                var derived = new Dictionary<string, string>
                                {
                                    { "rest", configured.RestUri.AbsoluteUri },
                                    { "realtime", configured.RealtimeUri.AbsoluteUri },
                                    { "sign_in", configured.SignInUri.AbsoluteUri },
                                    { "exchange", configured.ExchangeUri.AbsoluteUri },
                                };
                                foreach (var url in urls.EnumerateObject())
                                {
                                    string actual;
                                    derived.TryGetValue(url.Key, out actual);
                                    if (actual != String(url.Value)) return at + ": derived " + url.Key + " " + actual + ", not " + String(url.Value);
                                }
                            }
                            break;
                        }
                        case "expect_guidance":
                        {
                            var code = String(Property(step, "code"));
                            var surface = String(Property(step, "surface"));
                            ErrorGuidance guidance;
                            // Whether the code reports itself recognised, on the surfaces whose codes are open values.
                            bool? recognised = null;
                            switch (surface)
                            {
                                case "rest":
                                    if (latestRest == null || latestRest.Code != code) return at + ": no REST error with that code";
                                    guidance = latestRest.Guidance;
                                    recognised = latestRest.IsCodeRecognised;
                                    break;
                                case "http-status":
                                    if (latestRest == null || latestRest.Code != null) return at + ": no REST error without a body";
                                    if (latestRest.StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture) != code)
                                    {
                                        return at + ": no REST error with that status";
                                    }
                                    guidance = latestRest.Guidance;
                                    break;
                                case "ws":
                                    ServerFrame withError = null;
                                    for (var each = delivered.Count - 1; each >= 0 && withError == null; each--)
                                    {
                                        if (delivered[each].Error == code) withError = delivered[each];
                                    }
                                    if (withError == null) return at + ": no frame with that error was handed to the caller";
                                    guidance = withError.Guidance;
                                    recognised = withError.IsErrorRecognised;
                                    break;
                                case "ws-close":
                                    if (lastClose != code) return at + ": the session did not close so";
                                    guidance = session.CloseGuidance;
                                    break;
                                case "sdk":
                                    if (latestSdk == null || latestSdk.Code.Value != code) return at + ": no SDK error with that code";
                                    guidance = latestSdk.Guidance;
                                    break;
                                default:
                                    return at + ": unknown surface " + surface;
                            }

                            IHaivenJsonNode expectedRecognised;
                            if (step.TryGetProperty("recognised", out expectedRecognised))
                            {
                                if (recognised == null) return at + ": a " + surface + " code reports no recognition";
                                if (recognised.Value != (expectedRecognised.Kind == HaivenJsonKind.True))
                                {
                                    return at + ": recognised is " + recognised.Value;
                                }
                            }
                            var failure = GuidanceFailure(guidance, step);
                            if (failure != null) return at + ": " + failure;
                            break;
                        }
                        case "expectCredential":
                            var expectedAction = String(Property(step, "action"));
                            if (expectedAction == "retain")
                            {
                                if (answered < asked.Count) return at + ": asked to " + ActionName(asked[answered]);
                                break;
                            }

                            if (answered >= asked.Count) return at + ": asked nothing";
                            var askedAction = ActionName(asked[answered++]);
                            if (askedAction != expectedAction) return at + ": asked to " + askedAction;
                            break;
                        default:
                            return at + ": unknown step";
                    }
                }
            }
            finally
            {
                foreach (var each in sessions) each.Dispose();
            }

            return null;
        }

        /// <summary>
        /// Why <paramref name="guidance"/> does not meet an expect_guidance step: the
        /// id and action it names, a next step, and an https docs URL ending in the
        /// registry record's path, with no credential in either. Never the wording.
        /// </summary>
        private static string GuidanceFailure(ErrorGuidance guidance, IHaivenJsonNode step)
        {
            if (guidance == null) return "the error carries no guidance";
            if (guidance.Id != String(Property(step, "id"))) return "guidance id " + guidance.Id;
            IHaivenJsonNode action;
            if (step.TryGetProperty("action", out action) && guidance.Action != String(action))
            {
                return "guidance action " + guidance.Action;
            }
            if (string.IsNullOrWhiteSpace(guidance.NextStep)) return "empty next step";
            Uri docs;
            if (!Uri.TryCreate(guidance.DocsUrl, UriKind.Absolute, out docs) || docs.Scheme != Uri.UriSchemeHttps)
            {
                return "docs URL " + guidance.DocsUrl + " is not absolute https";
            }
            var path = RegistryDocs(guidance.Id);
            if (path == null) return "guidance " + guidance.Id + " is not in the registry";
            if (!guidance.DocsUrl.EndsWith(path, StringComparison.Ordinal)) return "docs URL does not end in " + path;
            foreach (var credential in Credentials.Values)
            {
                if (guidance.NextStep.Contains(credential) || guidance.DocsUrl.Contains(credential))
                {
                    return "guidance carries a credential";
                }
            }
            return null;
        }

        /// <summary>
        /// The docs path the compiled registry holds for a guidance id. The table is
        /// internal to Haiven.Sdk.Core, so it is read by reflection here rather than
        /// through the public lookup it is checking.
        /// </summary>
        private static string RegistryDocs(string id)
        {
            const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
            var table = typeof(ErrorGuidance).Assembly.GetType("Haiven.Sdk.GuidanceTable", true);
            var records = (IDictionary)table.GetField("Records", Hidden).GetValue(null);
            if (!records.Contains(id)) return null;
            var record = records[id];
            return (string)record.GetType()
                .GetProperty("Docs", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(record);
        }

        /// <summary>The corpus name of a credential action.</summary>
        private static string ActionName(HaivenCredentialAction action)
        {
            switch (action)
            {
                case HaivenCredentialAction.Clear:
                    return "clear";
                case HaivenCredentialAction.RetryFreshSocket:
                    return "retryFreshSocket";
                default:
                    return "retain";
            }
        }

        /// <summary>Replaces every {"ref": alias} with the request id bound to that alias.</summary>
        private static IHaivenJsonNode Resolve(IHaivenJsonNode node, IReadOnlyDictionary<string, string> bound)
        {
            return HaivenJson.Default.Parse(HaivenJson.Default.Write(writer => WriteResolved(writer, node, bound)));
        }

        private static void WriteResolved(
            IHaivenJsonWriter writer,
            IHaivenJsonNode node,
            IReadOnlyDictionary<string, string> bound)
        {
            if (node.Kind == HaivenJsonKind.Object)
            {
                var members = new List<KeyValuePair<string, IHaivenJsonNode>>(node.EnumerateObject());
                if (members.Count == 1 && members[0].Key == "ref")
                {
                    writer.WriteString(bound[String(members[0].Value)]);
                    return;
                }

                writer.WriteStartObject();
                foreach (var member in members)
                {
                    writer.WritePropertyName(member.Key);
                    WriteResolved(writer, member.Value, bound);
                }
                writer.WriteEndObject();
                return;
            }

            if (node.Kind == HaivenJsonKind.Array)
            {
                writer.WriteStartArray();
                foreach (var item in node.EnumerateArray()) WriteResolved(writer, item, bound);
                writer.WriteEndArray();
                return;
            }

            writer.WriteNode(node);
        }

        private static IHaivenJsonNode Property(IHaivenJsonNode node, string name)
        {
            IHaivenJsonNode value;
            if (!node.TryGetProperty(name, out value)) throw new InvalidDataException("missing property: " + name);
            return value;
        }

        private static bool HasProperty(IHaivenJsonNode node, string name)
        {
            IHaivenJsonNode ignored;
            return node.TryGetProperty(name, out ignored);
        }

        private static string String(IHaivenJsonNode node)
        {
            return node.GetString();
        }

        private static int Int(IHaivenJsonNode node)
        {
            return int.Parse(node.GetNumberText(), System.Globalization.CultureInfo.InvariantCulture);
        }

        private sealed class RecordingSocket : IHaivenSocket
        {
            internal readonly List<string> Sent = new List<string>();

            public event Action<string> Received = delegate { };
            public event Action<int, string> Closed = delegate { };

            public void Send(string payload)
            {
                Sent.Add(payload);
            }

            public void Close()
            {
                Closed(1000, string.Empty);
            }

            internal void Receive(string payload)
            {
                Received(payload);
            }

            internal void Finish(int code, string reason)
            {
                Closed(code, reason);
            }
        }
    }
}
