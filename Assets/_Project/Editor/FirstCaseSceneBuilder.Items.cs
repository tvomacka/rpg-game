using System;
using System.IO;
using RpgGame.Interaction;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgGame.Editor
{
    /// <summary>
    /// The models of the things on the case's containers (#8, M6), and the look of the visible traces.
    /// <para>
    /// Owner rule: the interface and the art never leak which item matters. Every thing a container lists, ordinary ones
    /// included, gets a model of the same level of detail as the clue items, marked with an <see cref="ItemModel"/> carrying
    /// the id of the action that looks at it. The traces differ only in how they look (withered against healthy herbs, a
    /// tarnished inkstand, mouldy bread), never in whether they are modelled. Simple primitives in flat colours, or KayKit
    /// models, about the size of the bottle on the desk so they read at the default camera.
    /// </para>
    /// Item parts keep their colliders, so hovering them hovers their container, but are left out of the NavMesh bake.
    /// </summary>
    public static partial class FirstCaseSceneBuilder
    {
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

        /// <summary>Every renderer under <paramref name="go"/> drawn with <paramref name="mat"/>.</summary>
        private static void Paint(GameObject go, Material mat)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
        }

        // ---------- Item models ----------

        /// <summary>
        /// Marks <paramref name="model"/> as (part of) the thing <paramref name="itemId"/> on its container, and leaves its
        /// colliders out of the NavMesh bake (they are only there so hovering the thing hovers its container).
        /// </summary>
        private static GameObject MarkItem(GameObject model, string itemId)
        {
            model.AddComponent<ItemModel>().Set(itemId);
            var modifier = model.AddComponent<NavMeshModifier>();
            modifier.ignoreFromBuild = true;
            return model;
        }

        /// <summary>An empty group for one item's primitives, at <paramref name="localPosition"/> on <paramref name="parent"/>.</summary>
        private static Transform ItemGroup(string itemId, Transform parent, Vector3 localPosition, float yaw = 0f)
        {
            var go = new GameObject("Item_" + itemId);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            MarkItem(go, itemId);
            return go.transform;
        }

        /// <summary>A primitive part of an item, in its group's space; <paramref name="size"/> is its full size in metres.</summary>
        private static GameObject ItemPart(string name, PrimitiveType type, Transform group, Vector3 position, Vector3 size,
                                           Material mat, Vector3 euler = default)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(group, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(euler);
            // Unity's cylinder and capsule are 2 units tall: halve y so size is the real height.
            go.transform.localScale = type is PrimitiveType.Cylinder or PrimitiveType.Capsule
                ? new Vector3(size.x, size.y / 2f, size.z)
                : size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>
        /// A row of three potted herbs (local +x along the sill), and a fourth thing at its east end: the water jug, the
        /// wooden bird. Both sills are laid out the same, so only the plants' colour tells them apart (the trace).
        /// </summary>
        private static void SillRow(Transform sill, Material plantMaterial, Action<Transform> fourthThing)
        {
            Transform herbs = ItemGroup("herbs", sill, Vector3.zero);
            GameObject a = Place("Prop_PlantPot_Small", herbs, new Vector3(-0.42f, 0f, 0f));
            GameObject b = Place("Prop_PlantPot_Large", herbs, new Vector3(-0.12f, 0f, 0f));
            b.transform.localScale = Vector3.one * 0.6f;
            GameObject c = Place("Prop_PlantPot_Small", herbs, new Vector3(0.16f, 0f, 0f), yaw: 40f);
            if (plantMaterial != null)
                foreach (GameObject plant in new[] { a, b, c })
                {
                    Paint(plant, plantMaterial);
                    plant.transform.localScale = Vector3.Scale(plant.transform.localScale, new Vector3(1f, 0.85f, 1f)); // drooping
                }

            fourthThing(sill);
        }

        /// <summary>A clay water jug with a handle and a spout lip, on the back windowsill.</summary>
        private static void WaterJug(Transform sill, ItemMaterials m)
        {
            Transform jug = ItemGroup("jug", sill, new Vector3(0.44f, 0f, 0f), yaw: -30f);
            ItemPart("Body", PrimitiveType.Sphere, jug, new Vector3(0f, 0.08f, 0f), new Vector3(0.15f, 0.16f, 0.15f), m.Clay);
            ItemPart("Neck", PrimitiveType.Cylinder, jug, new Vector3(0f, 0.18f, 0f), new Vector3(0.08f, 0.08f, 0.08f), m.Clay);
            ItemPart("Lip", PrimitiveType.Cylinder, jug, new Vector3(0f, 0.225f, 0f), new Vector3(0.1f, 0.02f, 0.1f), m.Clay);
            ItemPart("Handle", PrimitiveType.Cube, jug, new Vector3(0.085f, 0.14f, 0f), new Vector3(0.025f, 0.11f, 0.03f), m.Clay,
                new Vector3(0f, 0f, -15f));
        }

        /// <summary>A small bird carved from pale wood, on the front windowsill.</summary>
        private static void WoodenBird(Transform sill, ItemMaterials m)
        {
            Transform bird = ItemGroup("bird", sill, new Vector3(0.44f, 0f, 0f), yaw: 200f);
            ItemPart("Base", PrimitiveType.Cylinder, bird, new Vector3(0f, 0.01f, 0f), new Vector3(0.12f, 0.02f, 0.12f), m.PaleWood);
            ItemPart("Body", PrimitiveType.Sphere, bird, new Vector3(0f, 0.07f, 0f), new Vector3(0.16f, 0.1f, 0.1f), m.PaleWood);
            ItemPart("Head", PrimitiveType.Sphere, bird, new Vector3(0.07f, 0.13f, 0f), new Vector3(0.07f, 0.07f, 0.07f), m.PaleWood);
            ItemPart("Beak", PrimitiveType.Cube, bird, new Vector3(0.115f, 0.13f, 0f), new Vector3(0.035f, 0.015f, 0.015f), m.DarkWood);
            ItemPart("Tail", PrimitiveType.Cube, bird, new Vector3(-0.1f, 0.1f, 0f), new Vector3(0.07f, 0.015f, 0.05f), m.PaleWood,
                new Vector3(0f, 0f, 30f));
        }

        /// <summary>A goose quill lying on the desk beside the inkstand: a shaft and its vane.</summary>
        private static void Quill(Transform desk, Vector3 localPosition, ItemMaterials m)
        {
            Transform quill = ItemGroup("inkstand_quill", desk, localPosition, yaw: 25f);
            quill.name = "Quill";
            ItemPart("Shaft", PrimitiveType.Cylinder, quill, new Vector3(0f, 0.012f, 0f), new Vector3(0.012f, 0.3f, 0.012f), m.Feather,
                new Vector3(0f, 0f, 90f));
            ItemPart("Vane", PrimitiveType.Cube, quill, new Vector3(0.04f, 0.015f, 0f), new Vector3(0.2f, 0.01f, 0.05f), m.Feather);
            ItemPart("Nib", PrimitiveType.Cube, quill, new Vector3(-0.145f, 0.012f, 0f), new Vector3(0.03f, 0.012f, 0.012f), m.Ink);
        }

        /// <summary>A stack of folded business letters and a tallow candle stub in a clay holder, on the bookshelf.</summary>
        private static void Letters(Transform shelf, Vector3 localPosition, ItemMaterials m)
        {
            Transform letters = ItemGroup("letters", shelf, localPosition, yaw: 8f);
            for (int i = 0; i < 4; i++)
                ItemPart($"Letter{i + 1}", PrimitiveType.Cube, letters, new Vector3(0.006f * (i % 2), 0.008f + i * 0.016f, 0.004f * i),
                    new Vector3(0.2f, 0.014f, 0.14f), m.Paper, new Vector3(0f, i * 7f - 10f, 0f));
            ItemPart("Seal", PrimitiveType.Cylinder, letters, new Vector3(0.03f, 0.072f, 0.02f), new Vector3(0.04f, 0.008f, 0.04f), m.Wax);
        }

        private static void CandleStub(Transform shelf, Vector3 localPosition, ItemMaterials m)
        {
            Transform candle = ItemGroup("candle", shelf, localPosition);
            ItemPart("Holder", PrimitiveType.Cylinder, candle, new Vector3(0f, 0.015f, 0f), new Vector3(0.1f, 0.03f, 0.1f), m.Clay);
            ItemPart("Stub", PrimitiveType.Cylinder, candle, new Vector3(0f, 0.07f, 0f), new Vector3(0.055f, 0.08f, 0.055f), m.Tallow);
            ItemPart("Wick", PrimitiveType.Cube, candle, new Vector3(0f, 0.12f, 0f), new Vector3(0.008f, 0.02f, 0.008f), m.Ink);
        }

        /// <summary>
        /// A wooden hairbrush lying on the side table: an oval back, a handle, and a pale tuft of bristles. The size of the
        /// handkerchief and the prayer book beside it (the kit's stand-in, a cutting board, was twice their size: a clue item
        /// that stood out). Named "Hairbrush" as before.
        /// </summary>
        private static GameObject Hairbrush(Transform table, ItemMaterials m)
        {
            Transform brush = ItemGroup("hairbrush", table, Vector3.zero, yaw: 35f);
            brush.name = "Hairbrush";
            ItemPart("Back", PrimitiveType.Cylinder, brush, new Vector3(0.05f, 0.015f, 0f), new Vector3(0.11f, 0.03f, 0.08f), m.DarkWood);
            ItemPart("Bristles", PrimitiveType.Cylinder, brush, new Vector3(0.05f, 0.04f, 0f), new Vector3(0.09f, 0.02f, 0.065f), m.Tallow);
            ItemPart("Handle", PrimitiveType.Cube, brush, new Vector3(-0.07f, 0.012f, 0f), new Vector3(0.14f, 0.022f, 0.035f), m.DarkWood);
            return brush.gameObject;
        }

        /// <summary>A folded linen handkerchief, on the side table.</summary>
        private static void Handkerchief(Transform table, Vector3 localPosition, ItemMaterials m)
        {
            Transform cloth = ItemGroup("handkerchief", table, localPosition, yaw: -15f);
            ItemPart("Folded", PrimitiveType.Cube, cloth, new Vector3(0f, 0.01f, 0f), new Vector3(0.15f, 0.02f, 0.15f), m.Linen);
            ItemPart("Fold", PrimitiveType.Cube, cloth, new Vector3(0.015f, 0.025f, 0.015f), new Vector3(0.1f, 0.012f, 0.1f), m.Linen,
                new Vector3(0f, 45f, 0f));
        }

        /// <summary>A lidded clay crock of salt, on the kitchen's upper shelf.</summary>
        private static void SaltCrock(Transform shelf, Vector3 localPosition, ItemMaterials m)
        {
            Transform crock = ItemGroup("salt", shelf, localPosition);
            ItemPart("Crock", PrimitiveType.Cylinder, crock, new Vector3(0f, 0.08f, 0f), new Vector3(0.17f, 0.16f, 0.17f), m.Glaze);
            ItemPart("Lid", PrimitiveType.Cylinder, crock, new Vector3(0f, 0.17f, 0f), new Vector3(0.18f, 0.02f, 0.18f), m.GlazeDark);
            ItemPart("Knob", PrimitiveType.Sphere, crock, new Vector3(0f, 0.19f, 0f), new Vector3(0.05f, 0.04f, 0.05f), m.GlazeDark);
        }

        /// <summary>A row of three clay jars sealed with wax, on the kitchen's upper shelf.</summary>
        private static void Jars(Transform shelf, Vector3 localPosition, ItemMaterials m)
        {
            Transform jars = ItemGroup("jars", shelf, localPosition);
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 0.13f;
                float h = i == 1 ? 0.17f : 0.14f;
                ItemPart($"Jar{i + 1}", PrimitiveType.Cylinder, jars, new Vector3(x, h / 2f, 0f), new Vector3(0.11f, h, 0.11f), m.Clay);
                ItemPart($"Wax{i + 1}", PrimitiveType.Cylinder, jars, new Vector3(x, h + 0.01f, 0f), new Vector3(0.115f, 0.02f, 0.115f), m.Wax);
            }
        }

        /// <summary>
        /// The study's wall shelf (#8): a plain board on two brackets, with a row of KayKit books, the stack of letters and
        /// the candle stub on it, all in view from the default camera. (The kit's decorated shelf had its own books and a
        /// writing box that left no room, and hid the candle.) <paramref name="root"/> is the shelf's interactable; the board
        /// runs along x against the wall at <paramref name="wallZ"/>. The board itself is the container, not an item.
        /// </summary>
        private static void BuildBookshelf(Transform root, float wallZ, ItemMaterials m)
        {
            const float length = 1.1f, depth = 0.26f, thickness = 0.04f;
            float z = wallZ - depth / 2f - 0.01f - root.position.z; // local: against the wall
            GameObject board = ItemPart("Board", PrimitiveType.Cube, root, new Vector3(0f, 0f, z), new Vector3(length, thickness, depth), m.ShelfWood);
            foreach (float x in new[] { -length / 2f + 0.08f, length / 2f - 0.08f })
                ItemPart("Bracket", PrimitiveType.Cube, root, new Vector3(x, -0.09f, z + 0.03f), new Vector3(0.04f, 0.14f, depth * 0.7f), m.ShelfWood);
            float top = board.transform.position.y + thickness / 2f;

            // A row of books, standing (the ledger's model, upright, in a few cover colours).
            Transform books = ItemGroup("books", root, new Vector3(-0.3f, 0f, z));
            // Tints multiply the kit's yellow cover: white keeps it, the others turn it red-orange and leather brown.
            var covers = new[] { new Color(1f, 0.6f, 0.6f), Color.white, new Color(0.7f, 0.5f, 0.42f) };
            float cursor = books.position.x - 0.2f; // world x of the row's west end
            float boardZ = board.transform.position.z;
            for (int i = 0; i < covers.Length; i++)
            {
                GameObject book = Place("Prop_Ledger", books, Vector3.zero);
                book.name = $"Book{i + 1}";
                book.transform.localScale = Vector3.one * (i == 1 ? 0.95f : 0.85f);
                if (covers[i] != Color.white) Paint(book, Tinted(book, $"Item_BookCover{i + 1}", covers[i]));
                Bounds bb = PlaceholderArtBuilder.RendererBounds(book);
                book.transform.position += new Vector3(cursor - bb.min.x, 0f, boardZ - bb.center.z); // next in the row, mid-board
                cursor += bb.size.x + 0.005f;
                SitOn(book, top, top: false);
            }

            // The letters just past the last book, the candle stub at the board's east end.
            float boardEast = root.position.x + length / 2f;
            Letters(root, Vector3.zero, m);
            Transform letters = root.Find("Item_letters");
            letters.position = new Vector3(cursor + 0.04f + 0.11f, 0f, boardZ);
            RestOn(letters, top);
            CandleStub(root, Vector3.zero, m);
            Transform candle = root.Find("Item_candle");
            candle.position = new Vector3(boardEast - 0.1f, 0f, boardZ);
            RestOn(candle, top);
            if (cursor + 0.04f + 0.22f > boardEast - 0.16f)
                throw new InvalidOperationException($"The study's wall shelf is too short for its books, letters and candle stub " +
                                                    $"(the books end at x {cursor:0.00}, the board at {boardEast:0.00}).");
        }

        /// <summary>
        /// Furred patches of mould on the bread's crust (the trace): pale grey-green blots on its top, so it reads as mouldy
        /// and not as a fresh loaf at the default camera. They become part of the bread's model.
        /// </summary>
        private static void MouldOn(GameObject bread, ItemMaterials m)
        {
            Bounds b = PlaceholderArtBuilder.RendererBounds(bread);
            var spots = new[] { (-0.3f, -0.2f, 0.55f), (0.25f, 0.1f, 0.5f), (-0.05f, 0.3f, 0.45f), (0.1f, -0.3f, 0.4f) };
            for (int i = 0; i < spots.Length; i++)
            {
                (float fx, float fz, float size) = spots[i];
                float r = Mathf.Min(b.extents.x, b.extents.z) * size;
                var at = new Vector3(b.center.x + fx * b.extents.x, b.max.y - b.extents.y * 0.25f * (Mathf.Abs(fx) + Mathf.Abs(fz)),
                                     b.center.z + fz * b.extents.z);
                GameObject spot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                spot.name = $"Mould{i + 1}";
                spot.transform.SetParent(bread.transform, true);
                spot.transform.position = at;
                spot.transform.rotation = Quaternion.identity;
                spot.transform.localScale = Vector3.one; // reset, then set the world size below
                Vector3 lossy = spot.transform.lossyScale;
                spot.transform.localScale = new Vector3(r * 2f / lossy.x, r * 0.7f / lossy.y, r * 2f / lossy.z);
                spot.GetComponent<Renderer>().sharedMaterial = m.Mould;
                Object.DestroyImmediate(spot.GetComponent<Collider>()); // the bread's own collider is what gets hovered
            }
        }

        /// <summary>Moves an item group so its lowest point rests at world height <paramref name="y"/>.</summary>
        private static void RestOn(Transform item, float y) => SitOn(item.gameObject, y, top: false);
    }
}
