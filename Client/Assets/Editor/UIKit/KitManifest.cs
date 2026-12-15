using System;
using System.IO;
using UnityEngine;

namespace PuzzleParty.EditorTools.UIKit
{
    /// <summary>
    /// kit-manifest.json, written by design/kit/bake.mjs next to the baked sprites.
    /// All sizes are in design px (the 390x844 artboard) except <see cref="KitSpriteInfo.border"/>,
    /// which is in texture px.
    /// </summary>
    [Serializable]
    public class KitManifest
    {
        public const string SpriteFolder = "Assets/UI/Sprites/Kit";
        public const string Path = SpriteFolder + "/kit-manifest.json";

        public int scale;
        public KitSpriteInfo[] sprites;

        public static KitManifest Load()
        {
            if (!File.Exists(Path)) return null;
            return JsonUtility.FromJson<KitManifest>(File.ReadAllText(Path));
        }

        public KitSpriteInfo Find(string spriteName)
        {
            if (sprites == null) return null;
            foreach (KitSpriteInfo s in sprites)
                if (s.name == spriteName) return s;
            return null;
        }
    }

    [Serializable]
    public class KitSpriteInfo
    {
        public string name;
        public KitSize size;
        public KitEdges margins;  // transparent / shadow padding around the element
        public KitEdges border;   // 9-slice borders; all zero (or missing) = not sliced

        public bool IsSliced => border != null && (border.l + border.r + border.t + border.b) > 0;
    }

    [Serializable]
    public class KitSize { public float w, h; }

    [Serializable]
    public class KitEdges { public float l, r, t, b; }
}
