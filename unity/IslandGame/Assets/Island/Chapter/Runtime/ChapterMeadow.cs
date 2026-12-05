using System.Collections.Generic;
using UnityEngine;

namespace IslandGame {
    // The chapter kernel owns the corridors. Terrain, worn earth and the verge all use those same metres.
    public sealed class ChapterMeadow : MonoBehaviour {
        ChapterMapView map;
        ChapterPathMask road;
        TerrainData land;
        TerrainLayer earth;
        readonly List<TerrainLayer> toned = new List<TerrainLayer>();
        Rect bounds;
        ChapterBoundaryAssets library;
        System.Random random;
        bool palisade;
        public SourceEnvironmentGrass Grass { get; private set; }

        public void Build(ChapterMapView layout, Camera camera) {
            map = layout;
            road = new ChapterPathMask(layout);
            var area = road.Bounds;
            bounds = Rect.MinMaxRect(area.xMin - 23, area.yMin - 23, area.xMax + 23, area.yMax + 23);
            palisade = map.Tile == "C";
            random = new System.Random(palisade ? 904 : 752);
            var settings = Resources.Load<BattleDioramaSettings>("BattleDioramaSettings");
            var layers = settings.groundPalette.terrainLayers;
            int soil = System.Array.FindIndex(layers, layer => layer && layer.name == "GroundLayer1");
            if (soil < 0) throw new System.InvalidOperationException("Chapter meadow needs the Island earth terrain layer.");
            earth = Instantiate(layers[soil]);
            earth.diffuseRemapMax = ChapterGroundDressing.EarthRemapMax;
            layers[soil] = earth;
            ChapterLook.Mute(layers, toned);
            land = new TerrainData {
                name = "Chapter " + map.Tile + " terrain", heightmapResolution = 129,
                alphamapResolution = 256, size = new Vector3(bounds.width, 5, bounds.height),
                terrainLayers = layers
            };

            int n = land.heightmapResolution;
            var heights = new float[n,n];
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) {
                var p = Point(x / (n - 1f), z / (n - 1f));
                heights[z,x] = BankHeight(p, Clearance(p)) / land.size.y;
            }
            land.SetHeights(0, 0, heights);
            n = land.alphamapResolution;
            var weights = new float[n,n,layers.Length];
            int meadow = soil == 0 ? 1 : 0;
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) {
                var p = Point((x + .5f) / n, (z + .5f) / n);
                float worn = road.Weight(p.x, p.y);
                float variation = Mathf.PerlinNoise(p.x * .11f, p.y * .11f);
                float dirt = Mathf.Lerp(.03f + .12f * variation, .89f + .11f * variation, worn);
                weights[z,x,soil] = dirt;
                weights[z,x,meadow] = 1 - dirt;
            }
            land.SetAlphamaps(0, 0, weights);
            var ground = Terrain.CreateTerrainGameObject(land);
            ground.name = palisade ? "겹울목책 · 들판" : "흰억새마당 · 들판";
            ground.layer = ChapterBoundaryProps.SceneryLayer;
            ground.transform.SetParent(transform, false);
            ground.transform.localPosition = new Vector3(bounds.xMin, 0, bounds.yMin);
            var terrain = ground.GetComponent<Terrain>();
            terrain.materialTemplate = settings.terrain;
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 4;
            terrain.basemapDistance = 180;
            library = ChapterBoundaryAssets.Load();
            DressVerge();
            LandmarkGates();
            AddTrailDetails();
            SourceEnvironmentProps.Apply(transform);
            var plants = Resources.Load<SourceEnvironmentAssets>("SourceEnvironmentAssets");
            if (plants && plants.grassMaterial) {
                Grass = gameObject.AddComponent<SourceEnvironmentGrass>();
                Grass.bladeHeight = palisade ? .65f : 1.15f;
                Grass.InitializeMeadow(ChapterLook.Grass(plants), GrassPoints(), camera);
            }
        }

        IEnumerable<Vector3> GrassPoints() {
            // Patches thin out on the banks. The same mask that paints the wheel-worn centre keeps its grass clear.
            for (float z=bounds.yMin; z<bounds.yMax; z+=.63f)
            for (float x=bounds.xMin; x<bounds.xMax; x+=.63f) {
                var p=new Vector2(x+Between(0,.54f),z+Between(0,.54f));
                float gap=Clearance(p);
                if(gap>14 || road.Hides(new Vector3(p.x,0,p.y)))continue;
                float density=.27f+.68f*Mathf.PerlinNoise(57+p.x*.32f,11+p.y*.32f);
                if(Between(0,1)<density)yield return new Vector3(p.x,BankHeight(p,gap),p.y);
            }
        }

        void AddTrailDetails() {
            var fence=Resources.Load<GameObject>("NatureStream/PT_Modular_Fence_Wood_01");
            var poppy=Resources.Load<GameObject>("NatureStream/PT_Poppy_02");
            var pebble=Resources.Load<GameObject>("NatureStream/PT_Generic_Rock_01");
            foreach(var c in map.Corridors) for(int i=1;i<c.points.Length;i++) {
                var start=Flat(c.points[i-1]);var delta=Flat(c.points[i])-start;
                float length=delta.magnitude;var along=delta.normalized;var side=new Vector2(-along.y,along.x);
                for(float s=Between(1,3);s<length;s+=Between(4,7)) {
                    int sign=Between(0,1)<.5f?-1:1;
                    var p=start+along*s+side*sign*c.halfWidth*Between(.87f,1.07f);
                    if(road.Weight(p.x,p.y)>.6f)continue;
                    for(int j=0;j<3;j++){
                        var q=p+along*Between(-.65f,.65f)+side*Between(-.3f,.3f);
                        var detail=!palisade&&j!=0?poppy:pebble;
                        Scatter(detail,q,Between(0,360),Between(.45f,.94f));
                    }
                    if(palisade && c.region=="terrace" && sign>0 && s<length-3){
                        var row=start+along*s+side*(c.halfWidth+1.3f);
                        float yaw=-Mathf.Atan2(along.y,along.x)*Mathf.Rad2Deg;
                        Scatter(fence,row,yaw,1);Scatter(fence,row+along*2.05f,yaw+Between(-4,4),1);
                    }
                }
            }
        }

        void Scatter(GameObject prefab,Vector2 p,float yaw,float size){
            if(!prefab)return;
            var t=ChapterBoundaryProps.Place(prefab,transform,new ChapterSceneryEditData.Placement{
                source=prefab.name,at=new Vector3(p.x,BankHeight(p,Clearance(p)),p.y),yaw=yaw,scale=size
            },null);
            if(prefab.name.Contains("Fence")&&!t.GetComponent<BattleOccluder>())t.gameObject.AddComponent<BattleOccluder>();
        }

        Vector2 Point(float x, float z) => new Vector2(bounds.xMin + x * bounds.width, bounds.yMin + z * bounds.height);

        float Clearance(Vector2 p) {
            float gap = float.PositiveInfinity;
            foreach (var c in map.Corridors) {
                for (int i = 1; i < c.points.Length; i++)
                    gap = Mathf.Min(gap, ChapterPathMask.SegmentDistance(p, Flat(c.points[i-1]), Flat(c.points[i])) - c.halfWidth - c.margin);
                for (int i = 0; i < c.clearings.Length; i++)
                    gap = Mathf.Min(gap, Vector2.Distance(p, Flat(c.clearings[i])) - c.clearingHalfWidths[i]);
            }
            return gap;
        }

        static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
        static float BankHeight(Vector2 p, float gap) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1, 11, gap)) * (.35f + 2.7f * Mathf.PerlinNoise(23 + p.x * .06f, 63 + p.y * .055f));

        float Between(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
        void DressVerge() {
            // Empty intervals along each verge alternate with small stands of bushes, rocks and trees.
            for (float z = bounds.yMin + 2; z < bounds.yMax; z += 4)
            for (float x = bounds.xMin + 2; x < bounds.xMax; x += 4) {
                var p = new Vector2(x + Between(-1.5f, 1.5f), z + Between(-1.5f, 1.5f));
                float gap = Clearance(p);
                if (gap < .9f || gap > 17) continue;
                float grove = Mathf.PerlinNoise(100 + p.x * .08f, p.y * .09f);
                if (Between(0, 1) > .28f + grove * .54f) continue;
                float roll = Between(0, 1);
                string source = gap > 5 && roll < .31f ? "PT_Pine_Tree_03_green" :
                    roll < .56f ? "PT_Generic_Shrub_01_green" :
                    roll < .76f ? (palisade ? "PT_Fruit_Tree_01_logs" : "PT_River_Rock_Pile_02") :
                    roll < .91f ? "PT_Ore_Rock_01_split" : "PT_Pine_Tree_03_stump";
                Place(source, p, Between(0, 360), Between(.57f, 1f));
                if (roll > .55f && grove > .48f) {
                    var near = p + new Vector2(Between(-1.4f, 1.4f), Between(-1.4f, 1.4f));
                    if (Clearance(near) > .7f) Place("PT_Generic_Shrub_01_green", near, Between(0,360), Between(.36f,.60f));
                }
            }
        }

        void LandmarkGates() {
            foreach (var corridor in map.Corridors) {
                if (corridor.points.Length < 2) continue;
                var p = Flat(corridor.points[0]);
                var end = Flat(corridor.points[1]);
                var dir = (end - p).normalized;
                var side = new Vector2(-dir.y, dir.x);
                if (palisade) {
                    // Interrupted rows face the straight approach and open into the boss clearing.
                    int count = corridor.region == "boss" ? 2 : 4;
                    for (int i = 0; i < count; i++) foreach (int sign in new[]{-1,1}) {
                        var at = p + dir * (2 + i * 3.3f) + side * sign * (corridor.halfWidth + 1.2f);
                        if (Clearance(at) > .3f) Place("PT_Fruit_Tree_01_dead", at, Between(-18,18), Between(.37f,.53f));
                    }
                } else {
                    float reach = Mathf.Min(7, Vector2.Distance(p, end) * .65f);
                    var at = p + dir * reach + side * (corridor.halfWidth + 1.1f);
                    if (Clearance(at) > .3f) Place("PT_Menhir_Rock_02", at, Between(0,360), .55f);
                }
            }
        }

        void Place(string source, Vector2 p, float yaw, float scale) {
            var prefab = library ? library.Find(source) : null;
            if (!prefab) return;
            var at = new Vector3(p.x, BankHeight(p, Clearance(p)), p.y);
            var t = ChapterBoundaryProps.Place(prefab, transform, new ChapterSceneryEditData.Placement {
                source = source, at = at, yaw = yaw, scale = scale
            }, null);
            if (t.GetComponentInChildren<Renderer>() && !t.GetComponent<BattleOccluder>()) t.gameObject.AddComponent<BattleOccluder>();
        }

        void OnDestroy() {
            if (land) Destroy(land);
            if (earth) Destroy(earth);
            foreach (var layer in toned) if (layer) Destroy(layer);
        }
    }
}
