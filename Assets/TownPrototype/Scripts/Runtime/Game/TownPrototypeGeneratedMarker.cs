using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Marks a top-level object created by "Town Prototype > Generate Playable Scene".
    /// The generator skips any section whose marker already exists, so re-running it never duplicates
    /// objects or overwrites your edits. Delete a section's root object to have it rebuilt.
    /// </summary>
    [DisallowMultipleComponent]
    public class TownPrototypeGeneratedMarker : MonoBehaviour
    {
        public string sectionKey;
        public int generatorVersion = 1;
    }
}
