using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    /// <summary>
    /// Procedurally builds the first district of Harbor Bay, "Neon Downtown": a 7x7 street grid,
    /// neon towers, beachfront hotels, a boardwalk and beach to the east and the port to the south-east.
    /// It also owns the road graph used by traffic, police and GPS, and the per-block chunks used for streaming.
    /// Future districts (Marsh, Airport) are fenced off and shown as "coming soon" on the map.
    /// </summary>
    public class CityGenerator : MonoBehaviour
    {
        public const float WaterLevel = -0.6f;
        public const int Blocks = 7;
        public const int N = Blocks + 1;
        public const float BlockSize = 44f, RoadWidth = 14f, Cell = BlockSize + RoadWidth;
        public const float LandHalf = 235f;
        public const float Span = Blocks * Cell;
        public static readonly Vector3 Origin = new Vector3(-Span / 2f, 0f, -Span / 2f);

        public enum BlockType { Buildings, Park, Lot, Cinema, Police, Hospital, Safehouse, Hotel }

        public class Chunk { public Transform Root; public Vector3 Center; public float Radius; }

        public struct MapShape { public Rect R; public Color C; public string Label; }

        public Vector3[] Nodes;
        public List<int>[] Neighbors;
        public BlockType[,] Types = new BlockType[Blocks, Blocks];
        public readonly List<Chunk> Chunks = new List<Chunk>();
        public readonly List<MapShape> MapShapes = new List<MapShape>();
        public readonly List<Vector3> TokenSpots = new List<Vector3>();
        public readonly List<Vector3> ParkedCarSpots = new List<Vector3>();
        public readonly List<float> ParkedCarYaws = new List<float>();
        public readonly List<bool> ParkedCarPolice = new List<bool>();

        public Vector3 PlayerSpawn, PlayerSpawnB, MissionStart, MissionCarSpot, DropPoint, DockPoint,
            HospitalPoint, PoliceStationPoint, SafehousePoint;
        public float MissionCarYaw;

        System.Random rng;
        Transform root, staticRoot;

        static readonly Color Asphalt = new Color(0.17f, 0.16f, 0.2f);
        static readonly Color SidewalkCol = new Color(0.62f, 0.6f, 0.64f);
        static readonly Color Sand = new Color(0.96f, 0.84f, 0.62f);
        static readonly Color Concrete = new Color(0.5f, 0.5f, 0.52f);
        static readonly Color Grass = new Color(0.35f, 0.65f, 0.35f);
        static readonly Color Wood = new Color(0.62f, 0.45f, 0.3f);
        static readonly Color Water = new Color(0.1f, 0.55f, 0.66f);

        public static Vector3 NodePos(int i, int j) => Origin + new Vector3(i * Cell, 0f, j * Cell);
        public static Vector3 BlockCenter(int i, int j) => Origin + new Vector3((i + 0.5f) * Cell, 0f, (j + 0.5f) * Cell);
        public static int NodeIndex(int i, int j) => i + j * N;

        public int NearestNode(Vector3 p)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt((p.x - Origin.x) / Cell), 0, Blocks);
            int j = Mathf.Clamp(Mathf.RoundToInt((p.z - Origin.z) / Cell), 0, Blocks);
            return NodeIndex(i, j);
        }

        // ---------------- Generation ----------------

        public void Generate(int seed)
        {
            rng = new System.Random(seed);
            root = transform;
            staticRoot = new GameObject("Static").transform;
            staticRoot.SetParent(root, false);

            BuildRoadGraph();
            AssignBlockTypes();
            BuildTerrain();
            BuildRoadMarkings();
            for (int i = 0; i < Blocks; i++)
            for (int j = 0; j < Blocks; j++)
                BuildBlock(i, j);
            BuildBoardwalkAndBeach();
            BuildPort();
            BuildBoundaries();
            PickTokenSpots();

            StaticBatchingUtility.Combine(staticRoot.gameObject);
            foreach (var c in Chunks) StaticBatchingUtility.Combine(c.Root.gameObject);
        }

        void BuildRoadGraph()
        {
            Nodes = new Vector3[N * N];
            Neighbors = new List<int>[N * N];
            for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                int n = NodeIndex(i, j);
                Nodes[n] = NodePos(i, j);
                Neighbors[n] = new List<int>(4);
                if (i > 0) Neighbors[n].Add(NodeIndex(i - 1, j));
                if (i < Blocks) Neighbors[n].Add(NodeIndex(i + 1, j));
                if (j > 0) Neighbors[n].Add(NodeIndex(i, j - 1));
                if (j < Blocks) Neighbors[n].Add(NodeIndex(i, j + 1));
            }
        }

        void AssignBlockTypes()
        {
            for (int i = 0; i < Blocks; i++)
            for (int j = 0; j < Blocks; j++)
                Types[i, j] = BlockType.Buildings;
            for (int j = 1; j < Blocks - 1; j++) Types[Blocks - 1, j] = BlockType.Hotel;
            Types[3, 3] = BlockType.Park;
            Types[2, 3] = BlockType.Lot;
            Types[5, 1] = BlockType.Cinema;
            Types[1, 1] = BlockType.Police;
            Types[4, 5] = BlockType.Hospital;
            Types[2, 5] = BlockType.Safehouse;
        }

        void AddShape(float x0, float z0, float x1, float z1, Color c, string label = null)
        {
            MapShapes.Add(new MapShape { R = Rect.MinMaxRect(x0, z0, x1, z1), C = c, Label = label });
        }

        void BuildTerrain()
        {
            // Land slab (also the road surface)
            Util.Box("Land", staticRoot, new Vector3(0, -4f, 0), new Vector3(LandHalf * 2f, 8f, LandHalf * 2f), MaterialLibrary.Lit(Asphalt));
            AddShape(-LandHalf, -LandHalf, LandHalf, LandHalf, new Color(0.2f, 0.19f, 0.24f));

            // Sea floor and water surface
            Util.Box("SeaFloor", staticRoot, new Vector3(0, -7f, 0), new Vector3(1600f, 2f, 1600f), MaterialLibrary.Lit(new Color(0.75f, 0.68f, 0.5f)), true, false);
            var water = Util.Prim(PrimitiveType.Plane, "Water", staticRoot, new Vector3(0, WaterLevel, 0), new Vector3(160f, 1f, 160f), MaterialLibrary.Lit(Water), false, false);
            water.GetComponent<Renderer>().receiveShadows = false;

            // Locked districts shown on the map
            AddShape(-LandHalf, LandHalf, LandHalf, LandHalf + 160f, new Color(0.3f, 0.3f, 0.33f), "AIRPORT\n(coming soon)");
            AddShape(-LandHalf - 160f, -LandHalf, -LandHalf, LandHalf + 160f, new Color(0.27f, 0.36f, 0.28f), "MARSH\n(coming soon)");
        }

        void BuildRoadMarkings()
        {
            var yellow = MaterialLibrary.Lit(new Color(1f, 0.82f, 0.2f));
            for (int k = 0; k < N; k++)
            {
                float c = Origin.x + k * Cell;
                Util.Box("LineX", staticRoot, new Vector3(0, 0.01f, c), new Vector3(Span, 0.02f, 0.25f), yellow, false, false);
                Util.Box("LineZ", staticRoot, new Vector3(c, 0.012f, 0), new Vector3(0.25f, 0.02f, Span), yellow, false, false);
            }
        }

        Chunk NewChunk(string name, Vector3 center, float radius)
        {
            var c = new Chunk { Root = new GameObject(name).transform, Center = center, Radius = radius };
            c.Root.SetParent(root, false);
            Chunks.Add(c);
            return c;
        }

        void BuildBlock(int i, int j)
        {
            Vector3 c = BlockCenter(i, j);
            var chunk = NewChunk($"Block_{i}_{j}", c, BlockSize * 0.75f);
            var t = chunk.Root;
            Util.Box("Sidewalk", t, c, new Vector3(BlockSize, 0.3f, BlockSize), MaterialLibrary.Lit(SidewalkCol));
            float h = BlockSize / 2f;
            Color mapCol = new Color(0.55f, 0.5f, 0.62f);

            switch (Types[i, j])
            {
                case BlockType.Park:
                    mapCol = Grass;
                    Util.Box("Grass", t, c + Vector3.up * 0.17f, new Vector3(BlockSize - 5f, 0.05f, BlockSize - 5f), MaterialLibrary.Lit(Grass), false, false);
                    Util.Prim(PrimitiveType.Cylinder, "Fountain", t, c + Vector3.up * 0.5f, new Vector3(9f, 0.4f, 9f), MaterialLibrary.Lit(Concrete));
                    Util.Prim(PrimitiveType.Cylinder, "FountainWater", t, c + Vector3.up * 0.92f, new Vector3(8f, 0.05f, 8f), MaterialLibrary.Neon(MaterialLibrary.Cyan), false, false);
                    Util.Prim(PrimitiveType.Cylinder, "Jet", t, c + Vector3.up * 2f, new Vector3(0.6f, 1.2f, 0.6f), MaterialLibrary.Neon(MaterialLibrary.Cyan), false, false);
                    for (int k = 0; k < 10; k++)
                    {
                        float a = k / 10f * Mathf.PI * 2f;
                        Palm(t, c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 15f);
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        var dir = Quaternion.Euler(0, k * 90f + 45f, 0) * Vector3.forward;
                        Util.Box("Bench", t, c + dir * 8.5f + Vector3.up * 0.45f, new Vector3(2.2f, 0.5f, 0.7f), MaterialLibrary.Lit(Wood));
                    }
                    PlayerSpawn = c + new Vector3(-3f, 0.3f, -11f);
                    PlayerSpawnB = c + new Vector3(3f, 0.3f, -11f);
                    TokenSpots.Add(c + Vector3.up * 1.6f + Vector3.right * 2.5f);
                    break;

                case BlockType.Lot:
                    mapCol = new Color(0.3f, 0.3f, 0.36f);
                    Util.Box("LotAsphalt", t, c + Vector3.up * 0.16f, new Vector3(BlockSize - 4f, 0.03f, BlockSize - 4f), MaterialLibrary.Lit(new Color(0.13f, 0.12f, 0.16f)), false, false);
                    for (int k = -3; k <= 3; k++)
                        Util.Box("Line", t, c + new Vector3(k * 4.5f, 0.19f, 8f), new Vector3(0.15f, 0.02f, 5f), MaterialLibrary.Lit(Color.white), false, false);
                    Building(t, c + new Vector3(0, 0, -13f), 30f, 12f, 7f, MaterialLibrary.WallColors[3], MaterialLibrary.HotPink, true);
                    MissionStart = c + new Vector3(-h + 4f, 0.2f, 0f);
                    MissionCarSpot = c + new Vector3(0f, 0.6f, 8f);
                    MissionCarYaw = 180f;
                    AddParked(c + new Vector3(-9f, 0.6f, 8f), 180f);
                    AddParked(c + new Vector3(9f, 0.6f, 8f), 180f);
                    AddParked(c + new Vector3(13.5f, 0.6f, 8f), 180f);
                    break;

                case BlockType.Cinema:
                    mapCol = new Color(0.75f, 0.45f, 0.6f);
                    Building(t, c + new Vector3(0, 0, 8f), 34f, 24f, 16f, MaterialLibrary.WallColors[6], MaterialLibrary.Gold, false);
                    Util.Box("Marquee", t, c + new Vector3(0, 7f, -4.3f), new Vector3(26f, 3f, 1.2f), MaterialLibrary.Neon(MaterialLibrary.HotPink));
                    Util.Box("MarqueeTrim", t, c + new Vector3(0, 8.8f, -4.3f), new Vector3(27f, 0.5f, 1.4f), MaterialLibrary.Neon(MaterialLibrary.Gold), false, false);
                    Util.Box("LotAsphalt", t, c + new Vector3(0, 0.16f, -12f), new Vector3(BlockSize - 4f, 0.03f, 14f), MaterialLibrary.Lit(new Color(0.13f, 0.12f, 0.16f)), false, false);
                    DropPoint = c + new Vector3(0, 0.2f, -12f);
                    break;

                case BlockType.Police:
                    mapCol = new Color(0.3f, 0.45f, 0.85f);
                    Building(t, c + new Vector3(0, 0, 6f), 30f, 22f, 14f, new Color(0.85f, 0.88f, 0.95f), new Color(0.1f, 0.35f, 1f), false);
                    PoliceStationPoint = c + new Vector3(0, 0.3f, -12f);
                    AddParked(c + new Vector3(-10f, 0.6f, -12f), 90f, true);
                    AddParked(c + new Vector3(10f, 0.6f, -12f), 90f, true);
                    break;

                case BlockType.Hospital:
                    mapCol = new Color(0.92f, 0.92f, 0.95f);
                    Building(t, c + new Vector3(0, 0, 5f), 32f, 24f, 22f, new Color(0.95f, 0.95f, 0.97f), MaterialLibrary.Cyan, false);
                    Util.Box("CrossV", t, c + new Vector3(0, 18f, -7.2f), new Vector3(1.6f, 6f, 0.4f), MaterialLibrary.Neon(new Color(1f, 0.15f, 0.2f)), false, false);
                    Util.Box("CrossH", t, c + new Vector3(0, 18f, -7.2f), new Vector3(6f, 1.6f, 0.4f), MaterialLibrary.Neon(new Color(1f, 0.15f, 0.2f)), false, false);
                    HospitalPoint = c + new Vector3(0, 0.3f, -13f);
                    break;

                case BlockType.Safehouse:
                    mapCol = new Color(0.95f, 0.6f, 0.75f);
                    Building(t, c + new Vector3(-6f, 0, 4f), 24f, 20f, 12f, MaterialLibrary.WallColors[5], MaterialLibrary.Lime, true);
                    Building(t, c + new Vector3(12f, 0, 10f), 12f, 14f, 18f, MaterialLibrary.WallColors[3], MaterialLibrary.Cyan, false);
                    SafehousePoint = c + new Vector3(-6f, 0.3f, -8f);
                    break;

                case BlockType.Hotel:
                    mapCol = new Color(0.98f, 0.75f, 0.55f);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        float hh = 22f + (float)rng.NextDouble() * 30f;
                        var wall = MaterialLibrary.WallColors[rng.Next(4) == 0 ? 3 : (rng.Next(2) == 0 ? 0 : 7)];
                        Building(t, c + new Vector3(0, 0, k * 10.5f), 26f, 17f, hh, wall, MaterialLibrary.NeonColors[rng.Next(3)], true);
                    }
                    break;

                default:
                    BuildDowntownBlock(t, c);
                    break;
            }

            AddShape(c.x - h, c.z - h, c.x + h, c.z + h, mapCol);
        }

        void BuildDowntownBlock(Transform t, Vector3 c)
        {
            float centrality = 1f - Mathf.Clamp01(Util.Flat(c).magnitude / 260f);
            if (rng.NextDouble() < 0.25)
            {
                float fp = 26f + (float)rng.NextDouble() * 8f;
                float h = 30f + (float)rng.NextDouble() * (25f + 55f * centrality);
                Building(t, c, fp, fp, h, Util.Pick(MaterialLibrary.WallColors, rng), Util.Pick(MaterialLibrary.NeonColors, rng), true);
                return;
            }
            for (int a = -1; a <= 1; a += 2)
            for (int b = -1; b <= 1; b += 2)
            {
                Vector3 lot = c + new Vector3(a * 9.5f, 0, b * 9.5f);
                if (rng.NextDouble() < 0.15)
                {
                    // small plaza with a neon kiosk
                    Util.Box("Kiosk", t, lot + Vector3.up * 1.4f, new Vector3(3f, 2.5f, 3f), MaterialLibrary.Lit(Util.Pick(MaterialLibrary.WallColors, rng)));
                    Util.Box("KioskSign", t, lot + Vector3.up * 3f, new Vector3(3.4f, 0.6f, 3.4f), MaterialLibrary.Neon(Util.Pick(MaterialLibrary.NeonColors, rng)), false, false);
                    continue;
                }
                float w = 12f + (float)rng.NextDouble() * 5f;
                float d = 12f + (float)rng.NextDouble() * 5f;
                float h = 8f + (float)rng.NextDouble() * (12f + 45f * centrality);
                Building(t, lot, w, d, h, Util.Pick(MaterialLibrary.WallColors, rng), Util.Pick(MaterialLibrary.NeonColors, rng), rng.NextDouble() < 0.6);
            }
        }

        /// <summary>A building with lit window bands, neon accents and a rooftop sign, wrapped in an LODGroup.</summary>
        void Building(Transform parent, Vector3 basePos, float w, float d, float h, Color wall, Color neon, bool accents)
        {
            var b = new GameObject("Building").transform;
            b.SetParent(parent, false);
            b.position = basePos;
            Util.Box("Body", b, new Vector3(0, h / 2f + 0.15f, 0), new Vector3(w, h, d), MaterialLibrary.Lit(wall));

            var windowMat = MaterialLibrary.Neon(MaterialLibrary.WarmWindow);
            float step = Mathf.Max(4.2f, h / 8f);
            for (float y = 3.2f; y < h - 1.5f; y += step)
                Util.Box("Windows", b, new Vector3(0, y, 0), new Vector3(w + 0.06f, 1.1f, d + 0.06f), windowMat, false, false);

            if (accents)
            {
                var nm = MaterialLibrary.Neon(neon);
                Util.Box("NeonStrip", b, new Vector3(w / 2f, h * 0.45f, -d / 2f), new Vector3(0.35f, h * 0.8f, 0.35f), nm, false, false);
                Util.Box("NeonRim", b, new Vector3(0, h + 0.15f, 0), new Vector3(w + 0.25f, 0.35f, d + 0.25f), nm, false, false);
                if (rng.NextDouble() < 0.45)
                {
                    Util.Box("SignFrame", b, new Vector3(0, h + 1.8f, -d / 2f + 0.4f), new Vector3(w * 0.6f, 2.6f, 0.3f), MaterialLibrary.Lit(new Color(0.1f, 0.1f, 0.12f)), false, false);
                    Util.Box("Sign", b, new Vector3(0, h + 1.8f, -d / 2f + 0.2f), new Vector3(w * 0.55f, 2f, 0.2f), MaterialLibrary.Neon(Util.Pick(MaterialLibrary.NeonColors, rng)), false, false);
                }
            }
            else
            {
                Util.Box("Trim", b, new Vector3(0, 0.9f, -d / 2f - 0.05f), new Vector3(w * 0.8f, 0.3f, 0.1f), MaterialLibrary.Neon(neon), false, false);
            }

            var lod = b.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.012f, b.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
        }

        void Palm(Transform parent, Vector3 p)
        {
            float h = 6f + (float)rng.NextDouble() * 3f;
            Util.Prim(PrimitiveType.Cylinder, "Trunk", parent, p + Vector3.up * (h / 2f), new Vector3(0.35f, h / 2f, 0.35f), MaterialLibrary.Lit(new Color(0.5f, 0.36f, 0.24f)));
            for (int k = 0; k < 5; k++)
            {
                var leaf = Util.Box("Leaf", parent, p + Vector3.up * h, new Vector3(0.9f, 0.12f, 4f), MaterialLibrary.Lit(new Color(0.2f, 0.6f, 0.3f)), false);
                leaf.transform.rotation = Quaternion.Euler(18f, k * 72f, 0);
                leaf.transform.position += leaf.transform.forward * 1.6f;
            }
        }

        void AddParked(Vector3 p, float yaw, bool police = false)
        {
            ParkedCarSpots.Add(p);
            ParkedCarYaws.Add(yaw);
            ParkedCarPolice.Add(police);
        }

        void BuildBoardwalkAndBeach()
        {
            var chunk = NewChunk("Beachfront", new Vector3(245f, 0, 0), 250f);
            var t = chunk.Root;

            // Boardwalk between the last road and the sand
            float bwX0 = Span / 2f + RoadWidth / 2f, bwX1 = LandHalf;
            Util.Box("Boardwalk", t, new Vector3((bwX0 + bwX1) / 2f, 0f, 0f), new Vector3(bwX1 - bwX0, 0.3f, LandHalf * 2f), MaterialLibrary.Lit(Wood));
            AddShape(bwX0, -LandHalf, bwX1, LandHalf, Wood);
            for (float z = -LandHalf + 12f; z < LandHalf; z += 24f) Palm(t, new Vector3(bwX0 + 3f, 0.15f, z));
            for (float z = -LandHalf + 24f; z < LandHalf - 10f; z += 24f)
                Util.Box("Lamp", t, new Vector3(bwX1 - 1.5f, 2.5f, z), new Vector3(0.25f, 5f, 0.25f), MaterialLibrary.Neon(MaterialLibrary.HotPink), true, false);
            AddParked(new Vector3(bwX0 + 9f, 0.6f, 60f), 0f);
            AddParked(new Vector3(bwX0 + 9f, 0.6f, -90f), 180f);

            // Sloped sand from the boardwalk (y=0) down to the sea floor (y=-6)
            float x0 = LandHalf, x1 = LandHalf + 40f;
            float drop = 6f, run = x1 - x0;
            float angle = Mathf.Atan2(drop, run) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.Euler(0, 0, -angle);
            Vector3 topCenter = new Vector3((x0 + x1) / 2f, -drop / 2f, 0f);
            var beach = Util.Box("Beach", t, topCenter - rot * Vector3.up * 0.5f, new Vector3(Mathf.Sqrt(run * run + drop * drop) + 0.5f, 1f, LandHalf * 2f), MaterialLibrary.Lit(Sand));
            beach.transform.rotation = rot;
            AddShape(x0, -LandHalf, x1 - 25f, LandHalf, Sand);

            // Lifeguard towers and umbrellas
            for (int k = -2; k <= 2; k++)
            {
                Vector3 p = new Vector3(LandHalf + 6f, SandHeight(LandHalf + 6f), k * 85f);
                Util.Box("TowerLegs", t, p + Vector3.up * 1.5f, new Vector3(2.2f, 3f, 2.2f), MaterialLibrary.Lit(Color.white));
                Util.Box("TowerHut", t, p + Vector3.up * 3.8f, new Vector3(3f, 1.6f, 3f), MaterialLibrary.Lit(new Color(1f, 0.35f, 0.35f)));
                if (k == 1) TokenSpots.Add(p + new Vector3(-3f, 1.2f, 0f));
                for (int u = 0; u < 3; u++)
                {
                    Vector3 up = new Vector3(LandHalf + 3f + (float)rng.NextDouble() * 12f, 0, k * 85f + 15f + u * 9f);
                    up.y = SandHeight(up.x);
                    Util.Prim(PrimitiveType.Cylinder, "Pole", t, up + Vector3.up * 1.2f, new Vector3(0.1f, 1.2f, 0.1f), MaterialLibrary.Lit(Color.white), false, false);
                    Util.Prim(PrimitiveType.Sphere, "Umbrella", t, up + Vector3.up * 2.4f, new Vector3(3f, 0.5f, 3f), MaterialLibrary.Lit(Util.Pick(MaterialLibrary.NeonColors, rng)), false);
                }
            }
        }

        static float SandHeight(float x) => -Mathf.Clamp01((x - LandHalf) / 40f) * 6f;

        void BuildPort()
        {
            float x0 = 40f, x1 = LandHalf, z0 = -LandHalf - 95f, z1 = -LandHalf;
            var chunk = NewChunk("Port", new Vector3((x0 + x1) / 2f, 0, (z0 + z1) / 2f), 120f);
            var t = chunk.Root;
            Util.Box("PortSlab", t, new Vector3((x0 + x1) / 2f, -4f, (z0 + z1) / 2f), new Vector3(x1 - x0, 8f, z1 - z0), MaterialLibrary.Lit(Concrete));
            AddShape(x0, z0, x1, z1, Concrete, "PORT");

            // Container stacks
            for (int row = 0; row < 4; row++)
            for (int col = 0; col < 6; col++)
            {
                bool tokenStack = row == 2 && col == 3;
                if (rng.NextDouble() < 0.2 && !tokenStack) continue;
                Vector3 p = new Vector3(60f + col * 18f, 0, z1 - 18f - row * 11f);
                int stack = tokenStack ? 1 : 1 + rng.Next(3);  // the token sits on a single, climbable container
                for (int s = 0; s < stack; s++)
                    Util.Box("Container", t, p + Vector3.up * (1.3f + s * 2.6f), new Vector3(12f, 2.6f, 2.6f), MaterialLibrary.Lit(Util.Pick(MaterialLibrary.CarColors, rng)));
                if (tokenStack) TokenSpots.Add(p + Vector3.up * (stack * 2.6f + 0.8f));
            }

            // Cranes along the quay
            for (int k = 0; k < 3; k++)
            {
                Vector3 p = new Vector3(90f + k * 45f, 0, z0 + 6f);
                var orange = MaterialLibrary.Lit(new Color(1f, 0.5f, 0.15f));
                Util.Box("CraneLegL", t, p + new Vector3(-5f, 12f, 0), new Vector3(1.2f, 24f, 1.2f), orange);
                Util.Box("CraneLegR", t, p + new Vector3(5f, 12f, 0), new Vector3(1.2f, 24f, 1.2f), orange);
                Util.Box("CraneBoom", t, p + new Vector3(0, 24f, -10f), new Vector3(12f, 1.6f, 34f), orange, false);
                Util.Box("CraneLight", t, p + new Vector3(0, 25f, -26f), new Vector3(1f, 1f, 1f), MaterialLibrary.Neon(new Color(1f, 0.1f, 0.1f)), false, false);
            }

            // Warehouse "Dock 7"
            Building(t, new Vector3(x1 - 30f, 0, z0 + 25f), 28f, 18f, 10f, new Color(0.45f, 0.5f, 0.55f), MaterialLibrary.Sunset, false);
            DockPoint = new Vector3(x1 - 30f, 0.3f, z0 + 10f);
            Util.Box("QuayEdge", t, new Vector3((x0 + x1) / 2f, 0.25f, z0 + 0.5f), new Vector3(x1 - x0, 0.5f, 1f), MaterialLibrary.Lit(new Color(1f, 0.85f, 0.2f)));
        }

        void BuildBoundaries()
        {
            var fence = MaterialLibrary.Lit(new Color(0.9f, 0.4f, 0.15f));
            var stripe = MaterialLibrary.Lit(Color.white);
            // North: airport. West: marsh. Both closed until their district updates.
            Util.Box("NorthWall", staticRoot, new Vector3(0, 10f, LandHalf + 1f), new Vector3(LandHalf * 2f, 20f, 2f), null).GetComponent<Renderer>().enabled = false;
            Util.Box("WestWall", staticRoot, new Vector3(-LandHalf - 1f, 10f, 0), new Vector3(2f, 20f, LandHalf * 2f), null).GetComponent<Renderer>().enabled = false;
            for (float k = -LandHalf + 5f; k < LandHalf; k += 10f)
            {
                Util.Box("Barrier", staticRoot, new Vector3(k, 0.6f, LandHalf - 1f), new Vector3(8f, 1.2f, 0.5f), (int)(k / 10f) % 2 == 0 ? fence : stripe, false);
                Util.Box("Barrier", staticRoot, new Vector3(-LandHalf + 1f, 0.6f, k), new Vector3(0.5f, 1.2f, 8f), (int)(k / 10f) % 2 == 0 ? fence : stripe, false);
            }
            // Far ocean limits
            float far = 650f;
            Util.Box("OceanWallE", staticRoot, new Vector3(far, 0, 0), new Vector3(2f, 30f, far * 2f), null).GetComponent<Renderer>().enabled = false;
            Util.Box("OceanWallS", staticRoot, new Vector3(0, 0, -far), new Vector3(far * 2f, 30f, 2f), null).GetComponent<Renderer>().enabled = false;
        }

        void PickTokenSpots()
        {
            while (TokenSpots.Count < 12)
            {
                int i = rng.Next(Blocks), j = rng.Next(Blocks);
                Vector3 c = BlockCenter(i, j);
                var corner = new Vector3(rng.Next(2) == 0 ? -1 : 1, 0, rng.Next(2) == 0 ? -1 : 1) * (BlockSize / 2f - 1.5f);
                Vector3 p = c + corner + Vector3.up * 1.2f;
                bool dup = false;
                foreach (var s in TokenSpots) if (Vector3.Distance(s, p) < 10f) dup = true;
                if (!dup) TokenSpots.Add(p);
            }
        }

        // ---------------- Navigation helpers ----------------

        /// <summary>The four sidewalk corners pedestrians walk around in block (i, j).</summary>
        public static Vector3 SidewalkCorner(int i, int j, int corner)
        {
            float o = BlockSize / 2f - 1.5f;
            Vector3 c = BlockCenter(i, j);
            switch (corner & 3)
            {
                case 0: return c + new Vector3(-o, 0.15f, -o);
                case 1: return c + new Vector3(o, 0.15f, -o);
                case 2: return c + new Vector3(o, 0.15f, o);
                default: return c + new Vector3(-o, 0.15f, o);
            }
        }

        /// <summary>Right-hand lane point just after leaving node a towards node b.</summary>
        public Vector3 LaneEntry(int a, int b)
        {
            Vector3 dir = (Nodes[b] - Nodes[a]).normalized;
            return Nodes[a] + dir * 9f + Vector3.Cross(Vector3.up, dir) * 3.3f + Vector3.up * 0.6f;
        }

        /// <summary>Right-hand lane point just before reaching node b from node a.</summary>
        public Vector3 LaneExit(int a, int b)
        {
            Vector3 dir = (Nodes[b] - Nodes[a]).normalized;
            return Nodes[b] - dir * 9f + Vector3.Cross(Vector3.up, dir) * 3.3f + Vector3.up * 0.6f;
        }

        public Vector3 LaneMid(int a, int b, out float yaw)
        {
            Vector3 dir = (Nodes[b] - Nodes[a]).normalized;
            yaw = Quaternion.LookRotation(dir).eulerAngles.y;
            return (Nodes[a] + Nodes[b]) / 2f + Vector3.Cross(Vector3.up, dir) * 3.3f + Vector3.up * 0.6f;
        }

        /// <summary>A* over the street grid. Returns world points ending at the destination.</summary>
        public List<Vector3> FindPath(Vector3 from, Vector3 to)
        {
            int s = NearestNode(from), g = NearestNode(to);
            var result = new List<Vector3>();
            var cameFrom = new Dictionary<int, int>();
            var gScore = new Dictionary<int, float> { [s] = 0f };
            var open = new List<int> { s };
            var closed = new HashSet<int>();
            while (open.Count > 0)
            {
                int best = 0;
                float bestF = float.MaxValue;
                for (int k = 0; k < open.Count; k++)
                {
                    float f = gScore[open[k]] + Vector3.Distance(Nodes[open[k]], Nodes[g]);
                    if (f < bestF) { bestF = f; best = k; }
                }
                int cur = open[best];
                open.RemoveAt(best);
                if (cur == g) break;
                closed.Add(cur);
                foreach (int nb in Neighbors[cur])
                {
                    if (closed.Contains(nb)) continue;
                    float tentative = gScore[cur] + Cell;
                    if (gScore.TryGetValue(nb, out float old) && old <= tentative) continue;
                    gScore[nb] = tentative;
                    cameFrom[nb] = cur;
                    if (!open.Contains(nb)) open.Add(nb);
                }
            }
            var nodes = new List<int>();
            int n = g;
            nodes.Add(n);
            while (cameFrom.TryGetValue(n, out int prev)) { n = prev; nodes.Add(n); }
            nodes.Reverse();
            foreach (int k in nodes) result.Add(Nodes[k]);
            result.Add(to);
            return result;
        }
    }

    /// <summary>Enables only the city chunks near the player (world streaming).</summary>
    public class ChunkStreamer : MonoBehaviour
    {
        public CityGenerator City;
        float timer;

        void Update()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f || !City || GameManager.Instance == null) return;
            timer = 0.4f;
            Vector3 focus = GameManager.Instance.FocusPosition;
            float radius = GraphicsManager.StreamRadius;
            foreach (var c in City.Chunks)
            {
                bool on = Util.FlatDist(focus, c.Center) < radius + c.Radius;
                if (c.Root.gameObject.activeSelf != on) c.Root.gameObject.SetActive(on);
            }
        }
    }
}
