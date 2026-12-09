using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Marks a character or prop prefab that was built by the Town Prototype tools (from Editor/CharacterVisuals.json
    /// or TownAssets.PropPrefab). "Town Prototype > Update Existing Town Scene" rebuilds prefabs that carry this marker
    /// and leaves every other prefab alone. Remove this component (or replace the prefab with your own model) and your
    /// version is never overwritten.
    /// </summary>
    [DisallowMultipleComponent]
    public class GeneratedVisual : MonoBehaviour
    {
        public string visualId;
        public int version;
    }
}
