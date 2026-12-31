using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgGame.Editor
{
    /// <summary>
    /// The art assets the scene's objects are drawn with: flat colours, tinted and withered copies of KayKit materials
    /// for the visible traces (#8, M6), and the chalk circle's mesh. They are generated on every build, so a changed
    /// colour applies; which object uses which is the scene's, placed by hand (#52).
    /// <para>
    /// Owner rule: the interface and the art never leak which item matters. The traces differ only in how they look
    /// (withered against healthy herbs, a tarnished inkstand, mouldy bread), never in whether they are modelled.
    /// </para>
    /// </summary>
    public static partial class FirstCaseSceneBuilder
    {
        private const string MaterialsFolder = "Assets/_Project/Art/Placeholder";
        private const string ChalkCircleMeshPath = MaterialsFolder + "/ChalkCircle.asset";
        private const string PropPrefabs = PlaceholderArtBuilder.PropFolder;

        /// <summary>The chalk circle mesh's outer radius; the circle's collider in the scene is this size too.</summary>
        private const float ChalkCircleRadius = 0.5f;

        private static void GenerateArt()
        {
            _ = new Materials();
            _ = new ItemMaterials();
            Tinted(Prop("Prop_Inkstand"), "Trace_TarnishedInkstand", new Color(0.42f, 0.38f, 0.24f)); // brass gone dark
            Tinted(Prop("Prop_Ledger"), "Item_PrayerBook", new Color(0.5f, 0.22f, 0.2f)); // a dark cover, not the ledger's
            // The study shelf's books: tints multiply the kit's yellow cover into red-orange and leather brown.
            Tinted(Prop("Prop_Ledger"), "Item_BookCover1", new Color(1f, 0.6f, 0.6f));
            Tinted(Prop("Prop_Ledger"), "Item_BookCover3", new Color(0.7f, 0.5f, 0.42f));
            Tinted(Prop("Prop_Bread"), "Trace_MouldyBread", new Color(0.62f, 0.74f, 0.56f)); // furred grey-green
            // The back sill's herbs: the same pots as the front sill's, their greens turned a dry brown.
            Withered(Prop("Prop_PlantPot_Small"), "Trace_WitheredHerbs");
            Withered(Prop("Prop_Herbs"), "Trace_DriedHerbs"); // the kitchen shelf's herbs, dried to dust
            GetOrCreateChalkCircleMesh();
        }

        private static GameObject Prop(string name) => LoadPrefab($"{PropPrefabs}/{name}.prefab");

        private static GameObject LoadPrefab(string path) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(path)
            ?? throw new InvalidOperationException($"Missing prefab {path}. Run RpgGame → Rebuild Placeholder Art Prefabs.");

        private sealed class Materials
        {
            // Everything else is KayKit art; these have no kit equivalent.
            public readonly Material Grass = Get("Grass", new Color(0.36f, 0.52f, 0.30f));
            public readonly Material Roof = Get("Roof", new Color(0.55f, 0.25f, 0.20f));
            public readonly Material Marker = Get("Marker", new Color(1.00f, 0.85f, 0.20f));
            public readonly Material Chalk = Get("Chalk", new Color(0.90f, 0.90f, 0.86f));
            public readonly Material ClockHand = Get("ClockHand", new Color(0.12f, 0.10f, 0.08f));

            private static Material Get(string name, Color color)
            {
                string path = $"{MaterialsFolder}/M_{name}.mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (existing != null) return existing;

                Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                                ?? throw new InvalidOperationException("URP Lit shader not found.");
                var mat = new Material(shader) { name = $"M_{name}" };
                mat.SetColor("_BaseColor", color);
                AssetDatabase.CreateAsset(mat, path);
                return mat;
            }
        }

        /// <summary>Flat colours for the item primitives, and tinted copies of KayKit materials for the traces.</summary>
        private sealed class ItemMaterials
        {
            public readonly Material Clay = Flat("Item_Clay", new Color(0.70f, 0.42f, 0.28f));
            public readonly Material Glaze = Flat("Item_Glaze", new Color(0.80f, 0.76f, 0.66f));
            public readonly Material GlazeDark = Flat("Item_GlazeDark", new Color(0.45f, 0.40f, 0.34f));
            public readonly Material Wax = Flat("Item_Wax", new Color(0.62f, 0.14f, 0.12f));
            public readonly Material Tallow = Flat("Item_Tallow", new Color(0.93f, 0.89f, 0.74f));
            public readonly Material PaleWood = Flat("Item_PaleWood", new Color(0.86f, 0.74f, 0.55f));
            public readonly Material DarkWood = Flat("Item_DarkWood", new Color(0.30f, 0.20f, 0.13f));
            public readonly Material ShelfWood = Flat("Item_ShelfWood", new Color(0.60f, 0.36f, 0.24f)); // the kit's furniture brown
            public readonly Material Linen = Flat("Item_Linen", new Color(0.94f, 0.93f, 0.88f));
            public readonly Material Paper = Flat("Item_Paper", new Color(0.92f, 0.87f, 0.72f));
            public readonly Material Feather = Flat("Item_Feather", new Color(0.95f, 0.94f, 0.90f));
            public readonly Material Ink = Flat("Item_Ink", new Color(0.10f, 0.09f, 0.10f));
            public readonly Material Mould = Flat("Trace_Mould", new Color(0.80f, 0.84f, 0.72f)); // pale grey-green fur

            private static Material Flat(string name, Color color)
            {
                string path = $"{MaterialsFolder}/M_{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(Shader.Find("Universal Render Pipeline/Lit")
                                       ?? throw new InvalidOperationException("URP Lit shader not found.")) { name = $"M_{name}" };
                    AssetDatabase.CreateAsset(mat, path);
                }

                mat.SetColor("_BaseColor", color); // set on every build, so a changed colour applies
                mat.SetFloat("_Smoothness", 0.15f);
                EditorUtility.SetDirty(mat);
                return mat;
            }
        }

        // ---------- Traces ----------

        /// <summary>
        /// A copy of a KayKit model's material with its base colour multiplied by <paramref name="tint"/> (the tarnished
        /// inkstand, the mouldy bread, the prayer book's dark cover), so it keeps the kit's look.
        /// </summary>
        private static Material Tinted(GameObject model, string name, Color tint)
        {
            Material source = model.GetComponentInChildren<Renderer>().sharedMaterial;
            string path = $"{MaterialsFolder}/M_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(source) { name = $"M_{name}" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.CopyPropertiesFromMaterial(source);

            mat.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// A copy of a KayKit model's material whose atlas has every green turned a dull, dry brown, so plants look withered
        /// (or dried to dust) while their pots stay as they are. The atlas is shared by the whole pack, so only the plant's
        /// greens change; the copy is a texture of its own, the kit's atlas is never touched.
        /// </summary>
        private static Material Withered(GameObject model, string name)
        {
            Material source = model.GetComponentInChildren<Renderer>().sharedMaterial;
            var atlas = (Texture2D)source.GetTexture("_BaseMap");
            string atlasPath = AssetDatabase.GetAssetPath(atlas);
            string texPath = $"{MaterialsFolder}/T_{name}.png";

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(Path.Combine(Application.dataPath, "..", atlasPath)));
            Color[] pixels = tex.GetPixels();
            for (int i = 0; i < pixels.Length; i++) pixels[i] = WitheredColour(pixels[i]);
            tex.SetPixels(pixels);
            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", texPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            var src = (TextureImporter)AssetImporter.GetAtPath(atlasPath);
            var dst = (TextureImporter)AssetImporter.GetAtPath(texPath);
            dst.filterMode = src.filterMode;
            dst.mipmapEnabled = src.mipmapEnabled;
            dst.textureCompression = src.textureCompression;
            dst.sRGBTexture = src.sRGBTexture;
            dst.SaveAndReimport();

            Material mat = Tinted(model, name, Color.white);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Greens (yellow-green to blue-green) become a dull brown; every other colour is kept.</summary>
        public static Color WitheredColour(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (h < 0.17f || h > 0.5f || s < 0.2f) return c;
            Color brown = Color.HSVToRGB(0.075f, Mathf.Min(s, 0.55f), v * 0.62f);
            brown.a = c.a;
            return brown;
        }

        // ---------- Chalk circle ----------

        /// <summary>
        /// Two rings with a five-pointed star inside and ticks between them: reads as a drawn diagram from the
        /// isometric camera. Flat, facing up. Regenerated on every build (same asset, so its GUID stays).
        /// </summary>
        private static Mesh GetOrCreateChalkCircleMesh()
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            const float line = 0.04f;

            void Strip(Vector3 a, Vector3 b)
            {
                Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized) * (line / 2f);
                int start = verts.Count;
                verts.Add(a - side);
                verts.Add(a + side);
                verts.Add(b + side);
                verts.Add(b - side);
                // Both windings, so it shows whichever way the cross product turned out.
                tris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                tris.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }

            Vector3 OnCircle(float angle, float radius) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;

            void Ring(float radius, int segments)
            {
                for (int i = 0; i < segments; i++)
                    Strip(OnCircle(i * Mathf.PI * 2f / segments, radius), OnCircle((i + 1) * Mathf.PI * 2f / segments, radius));
            }

            float outer = ChalkCircleRadius - line, inner = ChalkCircleRadius * 0.78f;
            Ring(outer, 48);
            Ring(inner, 40);
            for (int i = 0; i < 5; i++) // star: join every second of five points on the inner ring
                Strip(OnCircle(Mathf.PI / 2f + i * Mathf.PI * 0.4f, inner), OnCircle(Mathf.PI / 2f + (i + 2) * Mathf.PI * 0.4f, inner));
            for (int i = 0; i < 12; i++) // ticks between the rings
                Strip(OnCircle(i * Mathf.PI / 6f, inner + line), OnCircle(i * Mathf.PI / 6f, outer - line));

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ChalkCircleMeshPath);
            bool created = mesh == null;
            if (created) mesh = new Mesh { name = "ChalkCircle" };
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            if (created) AssetDatabase.CreateAsset(mesh, ChalkCircleMeshPath);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
