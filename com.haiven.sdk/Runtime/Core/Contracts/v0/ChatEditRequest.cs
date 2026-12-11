// Vendored from codegen/emitted-contracts/v0/ChatEditRequest.cs by scripts/vendor-unity.py.
// Edit or regenerate the source, then run `make vendor-unity`.
// Generated from the published Haiven contract schemas. Do not edit by hand.
//
// The nullability of a presence discriminant is deliberate and is NOT derived
// from `required`.

#nullable enable

namespace Haiven.Sdk.Contracts.V0
{
	/// <summary>A request to replace a chat message's content.</summary>
	public sealed class ChatEditRequest
	{
		/// <summary>The chat message identifier.</summary>
		public string MessageId { get; set; } = null!;

		/// <summary>The user-authored message content.</summary>
		public string Content { get; set; } = null!;
	}
}
