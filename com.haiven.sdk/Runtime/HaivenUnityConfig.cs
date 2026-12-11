#nullable enable
using System;
using System.IO;
using UnityEngine;

namespace Haiven.Sdk
{
    /// <summary>
    /// Loads the configuration file Studio's config download gives a Unity game:
    /// <c>Assets/Resources/haiven.json</c>, read as the <c>haiven</c> text
    /// resource so it ships in a player build.
    /// </summary>
    public static class HaivenUnityConfig
    {
        /// <summary>The resource name of <c>Assets/Resources/haiven.json</c>.</summary>
        public const string DefaultResource = "haiven";

        /// <summary>Reads and validates the configuration resource.</summary>
        /// <exception cref="FileNotFoundException">There is no such resource.</exception>
        /// <exception cref="HaivenSdkException">The configuration is refused; see its <c>Code</c>.</exception>
        public static HaivenConfig Load(string resource = DefaultResource)
        {
            if (resource is null) throw new ArgumentNullException(nameof(resource));
            var asset = Resources.Load<TextAsset>(resource);
            if (asset is null)
            {
                throw new FileNotFoundException(
                    "No Haiven config: add Assets/Resources/" + resource + ".json, downloaded from Studio > SDK.",
                    "Assets/Resources/" + resource + ".json");
            }
            return HaivenConfig.FromJson(asset.text);
        }
    }
}
