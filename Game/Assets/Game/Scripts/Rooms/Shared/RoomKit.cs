using System.Collections.Generic;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Shared rooms v2 (docs/V6_SHARED_ROOMS.md): the art the runtime-built rooms use, kept in Resources so the player build
    /// carries it (the rooms are not in a scene). Written by the ProjectBuilder (<c>CreateRoomKit</c>): the custom kit
    /// (Models/Kit, Art/Scripts/build_shared_kit.py), a few v2 office props (Models/Props) and room props (Models/Rooms), and
    /// every room material by name (walls, floors, trims) so the shells match the office.
    /// </summary>
    public sealed class RoomKit : ScriptableObject
    {
        public GameObject[] Models = new GameObject[0];
        public Material[] Materials = new Material[0];

        static RoomKit _loaded;
        static bool _tried;
        Dictionary<string, GameObject> _models;
        Dictionary<string, Material> _mats;

        public static RoomKit Get()
        {
            if (!_tried) { _tried = true; _loaded = Resources.Load<RoomKit>("RoomKit"); if (_loaded == null) Debug.LogWarning("[RoomKit] Resources/RoomKit missing: run the ProjectBuilder"); }
            return _loaded;
        }

        public GameObject Model(string name)
        {
            if (_models == null)
            {
                _models = new Dictionary<string, GameObject>();
                foreach (var m in Models) if (m != null) _models[m.name] = m;
            }
            GameObject g;
            return name != null && _models.TryGetValue(name, out g) ? g : null;
        }

        public Material Mat(string name)
        {
            if (_mats == null)
            {
                _mats = new Dictionary<string, Material>();
                foreach (var m in Materials) if (m != null) _mats[m.name] = m;
            }
            Material mat;
            return name != null && _mats.TryGetValue(name, out mat) ? mat : null;
        }
    }
}
