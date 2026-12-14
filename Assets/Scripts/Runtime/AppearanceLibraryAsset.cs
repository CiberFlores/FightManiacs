using System;
using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Runtime
{
    /// <summary>Apariencias especiales (modelos que puede vestir cualquier luchador). Vive en Resources/Skins/AppearanceLibrary.</summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Appearance Library", fileName = "AppearanceLibrary")]
    public sealed class AppearanceLibraryAsset : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string id = "";
            public string displayName = "";
            [TextArea(1, 3)] public string description = "";
            public GameObject model;
            public Sprite portrait;
        }

        public List<Entry> entries = new List<Entry>();
    }
}
