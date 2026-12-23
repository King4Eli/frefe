using UnityEngine;

namespace Frefe.City
{
    // Every material the city generator uses. Created by the "frefe/Build City Scene" editor command,
    // and safe to tweak by hand afterwards.
    [CreateAssetMenu(menuName = "frefe/City Materials")]
    public class CityMaterials : ScriptableObject
    {
        [Header("Ground")]
        public Material asphalt;
        public Material sidewalk;
        public Material concrete;
        public Material paintWhite;
        public Material paintYellow;
        public Material grass;
        public Material hillGrass;
        public Material rock;
        public Material sand;
        public Material water;

        [Header("Buildings")]
        [Tooltip("0 blue glass, 1 dark glass, 2 white modern, 3 concrete, 4 brick, 5 peach stucco, 6 mint stucco")]
        public Material[] facades;
        public Material storefront;
        public Material roof;
        public Material[] awnings;

        [Header("Props")]
        public Material metal;
        public Material lampHead;
        public Material palmTrunk;
        public Material palmLeaf;
        public Material treeLeaf;
        public Material signalHousing;
        public Material bulbRed;
        public Material bulbYellow;
        public Material bulbGreen;

        [Header("Cars")]
        public Material[] carPaints;
        public Material carGlass;
        public Material tire;
        public Material taillight;

        [Header("Countryside")]
        public Material terrainMaterial;
        [Tooltip("grass, dry grass, rock, sand, dirt, farmland")]
        public TerrainLayer[] terrainLayers;
        [Tooltip("Instanced terrain trees: pines first, round tree last")]
        public GameObject[] forestTrees;
        public GameObject grassTuft;
        public Material barnRed;
        public Material barnRoof;
        public Material silo;

        [Header("Minimap (unlit)")]
        public Material mapLand;
        public Material mapRoad;
        public Material mapBlock;
        public Material mapBuilding;
        public Material mapPark;
        public Material mapBeach;
        public Color mapWater = new(0.24f, 0.36f, 0.45f);

        [Header("Texture scale (metres per texture repeat)")]
        public float asphaltTile = 8f;
        public float sidewalkTile = 2f;
        public float grassTile = 4f;
        public float hillTile = 45f;
        public float rockTile = 10f;
        public float sandTile = 5f;
        public float waterTile = 18f;
        public float roofTile = 4f;
        public Vector2 facadeTile = new(12f, 14f);      // 4 x 4 window cells of 3 m x 3.5 m
        public Vector2 storefrontTile = new(24f, 4.5f); // 4 shop fronts of 6 m
    }
}
