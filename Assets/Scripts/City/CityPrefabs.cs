using System;
using UnityEngine;

namespace Frefe.City
{
    // Imported art the generator mixes in with its procedural pieces. Built by "frefe/Import City Assets",
    // which wraps each source prefab so its pivot is centred at ground level and it has a collider.
    [CreateAssetMenu(menuName = "frefe/City Prefabs")]
    public class CityPrefabs : ScriptableObject
    {
        [Serializable]
        public struct Building
        {
            public GameObject prefab;
            public Vector3 size;   // footprint (x, z) and height, front facing -Z
        }

        public Building[] buildings = Array.Empty<Building>();
        public GameObject[] trees = Array.Empty<GameObject>();
        public GameObject[] cars = Array.Empty<GameObject>();   // root BoxCollider, facing +Z

        [Range(0, 1)] public float buildingChance = 0.75f;
        [Range(0, 1)] public float carChance = 0.5f;
    }
}
