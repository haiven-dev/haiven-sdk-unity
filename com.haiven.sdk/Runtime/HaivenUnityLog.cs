#nullable enable
using System;
using UnityEngine;

namespace Haiven.Sdk
{
    /// <summary>
    /// How the package logs an error it cannot hand to the game. A Haiven error
    /// that carries guidance logs in the default form,
    /// <c>haiven[&lt;code&gt;]: &lt;message&gt; | next: &lt;next step&gt; | &lt;docs URL&gt;</c>,
    /// so the console's one-line summary already says what to do; the exception
    /// follows for its stack. Any other exception logs as Unity logs it.
    /// </summary>
    public static class HaivenUnityLog
    {
        /// <summary>Logs <paramref name="error"/>, in the default form when it carries guidance.</summary>
        public static void Exception(Exception error)
        {
            if (error is null) throw new ArgumentNullException(nameof(error));
            if (ErrorGuidance.TryDescribe(error, out var line))
            {
                Debug.LogError(line + "\n" + error);
                return;
            }
            Debug.LogException(error);
        }
    }
}
