// Vendored from sdks/dotnet/Haiven.Sdk/SystemTextJsonFriends.cs by scripts/vendor-unity.py.
// Edit or regenerate the source, then run `make vendor-unity`.
#nullable enable
using System.Runtime.CompilerServices;

// ContractsJson is internal. The opt-in System.Text.Json adapter calls it for
// the Preview 1 shims. This file is part of Haiven.Sdk.Core: vendor-unity copies
// it there, and the Unity adapter's assembly name is not the dotnet one.
[assembly: InternalsVisibleTo("Haiven.Sdk.SystemTextJson")]
[assembly: InternalsVisibleTo("Haiven.Sdk.SystemTextJson.Unity")]
