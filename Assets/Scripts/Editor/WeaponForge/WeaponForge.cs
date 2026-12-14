using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace BON.Editor
{
    /// <summary>
    /// Procedurally forges the tiered melee weapon set (8 types x 6 tiers): meshes, tileable textures, shared Standard
    /// materials (with per-item Material Variants), Art/Object/Pickup prefabs, WeaponItem assets and inventory icons.
    ///
    /// Every item lives in Assets/Data/Items/Weapons/Melee/&lt;Name&gt;/ like the hand-made weapons did, and every Object
    /// prefab shares one hierarchy so hand and sheath slots (which mount models at identity) treat them all alike:
    ///   Object_Weapon_Melee_X (identity) / WeaponPivot (HandPivotRotation or ShieldPivotRotation) / Art (grip at origin) / Model
    /// Shields keep their Art transform at the board centre (ShieldFaceOffset): PlayerAnimatorHandler.ShieldFace treats
    /// the parent of the mesh as the shield face. Re-running regenerates everything in place, keeping asset GUIDs.
    /// </summary>
    public static class WeaponForge
    {
        public enum Tier { Wood, Stone, Bronze, Iron, Steel, Elvish }
        public enum WeaponType { Shortsword, Sword, Greatsword, Axe, Greataxe, Mace, GreatMace, Shield }

        public const string Root = "Assets/Data/Items/Weapons/Melee";
        public const string CommonFolder = Root + "/_Common";
        private const string TextureFolder = CommonFolder + "/Textures";
        private const string MaterialFolder = CommonFolder + "/Materials";
        private const string IconFolder = "Assets/Data/Interface/Icons/Weapons/Melee";
        private const int TextureSize = 256;
        private const int IconSize = 256;

        /// <summary>WeaponPivot rotation for every hand-held weapon (grip in the palm, blade/head along pivot +Y).</summary>
        public static readonly Quaternion HandPivotRotation = new Quaternion(0.63314587f, 0.13314621f, -0.13363044f, 0.75069386f);
        /// <summary>WeaponPivot rotation for every shield (handle bar in the palm, face along pivot +Z).</summary>
        public static readonly Quaternion ShieldPivotRotation = new Quaternion(-0.52339864f, 0.49984294f, 0.35662672f, 0.59078616f);
        /// <summary>Shield face (board centre) relative to the handle, in WeaponPivot space.</summary>
        public static readonly Vector3 ShieldFaceOffset = new Vector3(0f, 0f, 0.082f);
        // Left-hand correction tuned for shields on this rig (used by WeaponHolderSlot for the left hand only).
        private static readonly Vector3 ShieldLeftHandPosition = new Vector3(-0.00585f, -0.00837f, -0.02493f);
        private static readonly Vector3 ShieldLeftHandRotation = new Vector3(-2.2601f, 12.54431f, -27.4637f);

        private struct TypeStats
        {
            public int Damage;      // Iron-tier base damage
            public int Critical;    // backstab / riposte multiplier
            public float HoldTime;  // seconds to charge a heavy attack

            public TypeStats(int damage, int critical, float holdTime) { Damage = damage; Critical = critical; HoldTime = holdTime; }
        }

        // Quick blades crit hard and charge fast; heavy two-handers hit hard but charge slowly.
        private static readonly Dictionary<WeaponType, TypeStats> Stats = new Dictionary<WeaponType, TypeStats>
        {
            { WeaponType.Shortsword, new TypeStats(18, 5, 0.5f) },
            { WeaponType.Sword,      new TypeStats(25, 4, 0.65f) },
            { WeaponType.Greatsword, new TypeStats(36, 3, 0.85f) },
            { WeaponType.Axe,        new TypeStats(27, 4, 0.7f) },
            { WeaponType.Greataxe,   new TypeStats(40, 3, 0.95f) },
            { WeaponType.Mace,       new TypeStats(26, 3, 0.7f) },
            { WeaponType.GreatMace,  new TypeStats(39, 3, 1f) },
            { WeaponType.Shield,     new TypeStats(10, 2, 0.65f) },
        };

        // Material quality scales damage; weight/balance scales heavy-charge time.
        private static readonly Dictionary<Tier, float> TierDamage = new Dictionary<Tier, float>
        {
            { Tier.Wood, 0.55f }, { Tier.Stone, 0.75f }, { Tier.Bronze, 0.9f }, { Tier.Iron, 1f }, { Tier.Steel, 1.2f }, { Tier.Elvish, 1.4f },
        };

        private static readonly Dictionary<Tier, float> TierHoldTime = new Dictionary<Tier, float>
        {
            { Tier.Wood, 0.9f }, { Tier.Stone, 1.15f }, { Tier.Bronze, 1f }, { Tier.Iron, 1f }, { Tier.Steel, 0.95f }, { Tier.Elvish, 0.85f },
        };

        // Material per submesh slot: Primary (blade/head/face), Fitting (guard/pommel/rim/lashing), Grip, Haft, Accent.
        private static readonly Dictionary<Tier, string[]> Palette = new Dictionary<Tier, string[]>
        {
            { Tier.Wood,   new[] { "Wood_Light", "Wood_Dark", "Cloth_Wrap", "Wood_Haft", "Iron_Dark" } },
            { Tier.Stone,  new[] { "Stone_Flint", "Rawhide", "Leather_Brown", "Wood_Haft", "Bone" } },
            { Tier.Bronze, new[] { "Bronze", "Bronze_Dark", "Leather_Brown", "Wood_Dark", "Verdigris" } },
            { Tier.Iron,   new[] { "Iron", "Iron_Dark", "Leather_Brown", "Wood_Haft", "Brass" } },
            { Tier.Steel,  new[] { "Steel", "Steel_Black", "Leather_Black", "Wood_Dark", "Brass" } },
            { Tier.Elvish, new[] { "Mithril", "Elven_Gold", "Leather_Green", "Wood_Pale", "Elven_Gem" } },
        };

        private enum Pattern { Wood, Stone, Metal, Leather, None }

        private sealed class MaterialDef
        {
            public string Name;
            public Color Color;
            public Pattern Pattern;
            public float Metallic;
            public float Smoothness;
            public Color Emission = Color.black;

            public MaterialDef(string name, Color color, Pattern pattern, float metallic, float smoothness)
            {
                Name = name; Color = color; Pattern = pattern; Metallic = metallic; Smoothness = smoothness;
            }
        }

        private static readonly MaterialDef[] MaterialDefs =
        {
            new MaterialDef("Wood_Light", new Color(0.72f, 0.53f, 0.33f), Pattern.Wood, 0f, 0.25f),
            new MaterialDef("Wood_Dark", new Color(0.40f, 0.26f, 0.15f), Pattern.Wood, 0f, 0.3f),
            new MaterialDef("Wood_Haft", new Color(0.55f, 0.38f, 0.22f), Pattern.Wood, 0f, 0.28f),
            new MaterialDef("Wood_Pale", new Color(0.85f, 0.78f, 0.64f), Pattern.Wood, 0f, 0.35f),
            new MaterialDef("Cloth_Wrap", new Color(0.78f, 0.72f, 0.60f), Pattern.Leather, 0f, 0.12f),
            new MaterialDef("Leather_Brown", new Color(0.42f, 0.26f, 0.15f), Pattern.Leather, 0f, 0.35f),
            new MaterialDef("Leather_Black", new Color(0.13f, 0.11f, 0.10f), Pattern.Leather, 0f, 0.4f),
            new MaterialDef("Leather_Green", new Color(0.12f, 0.30f, 0.26f), Pattern.Leather, 0f, 0.45f),
            new MaterialDef("Rawhide", new Color(0.78f, 0.68f, 0.50f), Pattern.Leather, 0f, 0.2f),
            new MaterialDef("Stone_Flint", new Color(0.38f, 0.37f, 0.38f), Pattern.Stone, 0f, 0.45f),
            new MaterialDef("Bone", new Color(0.86f, 0.82f, 0.70f), Pattern.Stone, 0f, 0.3f),
            new MaterialDef("Bronze", new Color(0.80f, 0.54f, 0.29f), Pattern.Metal, 1f, 0.62f),
            new MaterialDef("Bronze_Dark", new Color(0.52f, 0.33f, 0.17f), Pattern.Metal, 1f, 0.5f),
            new MaterialDef("Verdigris", new Color(0.32f, 0.60f, 0.50f), Pattern.Stone, 0.2f, 0.3f),
            new MaterialDef("Iron", new Color(0.48f, 0.48f, 0.49f), Pattern.Metal, 0.9f, 0.5f),
            new MaterialDef("Iron_Dark", new Color(0.26f, 0.26f, 0.27f), Pattern.Metal, 0.85f, 0.38f),
            new MaterialDef("Steel", new Color(0.80f, 0.82f, 0.85f), Pattern.Metal, 1f, 0.82f),
            new MaterialDef("Steel_Black", new Color(0.16f, 0.16f, 0.18f), Pattern.Metal, 0.9f, 0.6f),
            new MaterialDef("Brass", new Color(0.86f, 0.66f, 0.32f), Pattern.Metal, 1f, 0.7f),
            new MaterialDef("Mithril", new Color(0.86f, 0.90f, 0.96f), Pattern.Metal, 1f, 0.9f),
            new MaterialDef("Elven_Gold", new Color(0.95f, 0.80f, 0.50f), Pattern.Metal, 1f, 0.82f),
            new MaterialDef("Elven_Gem", new Color(0.25f, 0.95f, 0.85f), Pattern.None, 0f, 0.95f) { Emission = new Color(0.08f, 0.55f, 0.5f) },
        };

        private sealed class Forged
        {
            public string Id;
            public WeaponType Type;
            public GameObject ArtPrefab;
            public WeaponItem Item;
        }

        [MenuItem("Tools/Items/Forge Tiered Weapons")]
        private static void ForgeFromMenu()
        {
            Debug.Log("[WeaponForge]\n" + ForgeAll());
        }

        /// <summary>Generates (or regenerates) every weapon. Returns a per-weapon report.</summary>
        public static string ForgeAll()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Forge weapons outside Play Mode.");

            EnsureFolder(TextureFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(IconFolder);

            Dictionary<string, Material> materials = BuildMaterials(BuildTextures());

            List<Forged> forged = new List<Forged>();
            StringBuilder report = new StringBuilder();
            foreach (Tier tier in Enum.GetValues(typeof(Tier)))
            foreach (WeaponType type in Enum.GetValues(typeof(WeaponType)))
            {
                Forged f = ForgeOne(tier, type, materials, out int triangles);
                forged.Add(f);
                report.AppendLine($"{f.Id}: {triangles} tris, dmg {f.Item.baseDamage}, crit x{f.Item.criticalDamageMultiplier}, heavy {f.Item.heavyAttackHoldTime:0.00}s");
            }

            AssetDatabase.SaveAssets();
            RenderIcons(forged);
            AssetDatabase.SaveAssets();
            return report.ToString();
        }

        public static bool IsTwoHanded(WeaponType type) =>
            type == WeaponType.Greatsword || type == WeaponType.Greataxe || type == WeaponType.GreatMace;

        public static string DisplayName(Tier tier, WeaponType type)
        {
            string prefix = tier == Tier.Wood ? "Wooden" : tier.ToString();
            string noun = type == WeaponType.GreatMace ? "Great Mace" : type.ToString();
            return prefix + " " + noun;
        }

        /// <summary>Folder / asset-name stem, e.g. "Iron_Sword", "Wooden_Great_Mace".</summary>
        public static string AssetName(Tier tier, WeaponType type) => DisplayName(tier, type).Replace(' ', '_');

        public static string ItemPath(Tier tier, WeaponType type)
        {
            string name = AssetName(tier, type);
            return $"{Root}/{name}/Item_Weapon_Melee_{name}.asset";
        }

        public static string PickupPath(Tier tier, WeaponType type)
        {
            string name = AssetName(tier, type);
            return $"{Root}/{name}/Pickup_Weapon_Melee_{name}.prefab";
        }

        public static string ArtPath(Tier tier, WeaponType type)
        {
            string name = AssetName(tier, type);
            return $"{Root}/{name}/Art_Weapon_Melee_{name}.prefab";
        }

        // =================================================================== per-weapon assets

        private static Forged ForgeOne(Tier tier, WeaponType type, Dictionary<string, Material> materials, out int triangles)
        {
            string id = AssetName(tier, type);
            string folder = $"{Root}/{id}";
            string materialFolder = folder + "/Materials";
            EnsureFolder(materialFolder);
            bool isShield = type == WeaponType.Shield;

            ForgeMeshKit kit = new ForgeMeshKit();
            ForgeDesigns.Build(kit, tier, type, new System.Random(StableHash(tier + "_" + type)));
            if (isShield) kit.Translate(-ShieldFaceOffset); // mesh origin = shield face
            triangles = kit.TriangleCount;
            Mesh mesh = SaveMesh(kit.ToMesh("Mesh_Weapon_Melee_" + id, out int[] slots), $"{folder}/Mesh_Weapon_Melee_{id}.asset");

            // Each item gets its own Material Variants (its "shortcuts") that inherit everything from the common materials.
            Material[] rendererMaterials = new Material[slots.Length];
            HashSet<string> keep = new HashSet<string>();
            for (int i = 0; i < slots.Length; i++)
            {
                rendererMaterials[i] = MaterialVariant(materials[Palette[tier][slots[i]]], materialFolder);
                keep.Add(AssetDatabase.GetAssetPath(rendererMaterials[i]));
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { materialFolder }))
            {
                string stale = AssetDatabase.GUIDToAssetPath(guid);
                if (!keep.Contains(stale)) AssetDatabase.DeleteAsset(stale);
            }

            // Art: the bare visual shared by the held model and the pickup. Root = grip (or shield face), child = mesh.
            GameObject art = new GameObject("Art_Weapon_Melee_" + id);
            GameObject model = new GameObject("Model");
            model.transform.SetParent(art.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            model.AddComponent<MeshRenderer>().sharedMaterials = rendererMaterials;
            GameObject artPrefab = SavePrefab(art, $"{folder}/Art_Weapon_Melee_{id}.prefab");

            TypeStats stats = Stats[type];
            int damage = Mathf.Max(1, Mathf.RoundToInt(stats.Damage * TierDamage[tier]));

            // Object: what WeaponHolderSlot instantiates (at identity) in hand and sheath slots.
            GameObject root = new GameObject("Object_Weapon_Melee_" + id);
            Transform pivot = new GameObject("WeaponPivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.localRotation = isShield ? ShieldPivotRotation : HandPivotRotation;
            GameObject held = (GameObject)PrefabUtility.InstantiatePrefab(artPrefab);
            held.transform.SetParent(pivot, false);
            held.transform.localPosition = isShield ? ShieldFaceOffset : Vector3.zero;
            BoxCollider box = held.AddComponent<BoxCollider>();
            Bounds b = mesh.bounds;
            box.center = b.center;
            box.size = new Vector3(Mathf.Max(b.size.x, 0.06f), b.size.y, Mathf.Max(b.size.z, 0.06f));
            held.AddComponent<DamageCollider>().CurrentWeaponDamage = damage;
            GameObject objectPrefab = SavePrefab(root, $"{folder}/Object_Weapon_Melee_{id}.prefab");

            // Item data, set up the same way as the hand-made melee items.
            string itemPath = $"{folder}/Item_Weapon_Melee_{id}.asset";
            WeaponItem item = AssetDatabase.LoadAssetAtPath<WeaponItem>(itemPath);
            bool isNew = item == null;
            if (isNew) item = ScriptableObject.CreateInstance<WeaponItem>();
            item.itemName = DisplayName(tier, type);
            item.modelPrefab = objectPrefab;
            item.isUnarmed = false;
            item.isBow = false;
            item.isOffHand = false;
            item.isShield = isShield;
            item.isTwoHand = IsTwoHanded(type);
            item.isHeavy = IsTwoHanded(type);
            item.isLight = !item.isTwoHand && !isShield;
            item.heavyAttackHoldTime = Mathf.Round(stats.HoldTime * TierHoldTime[tier] * 20f) / 20f;
            item.leftHandPositionOffset = isShield ? ShieldLeftHandPosition : Vector3.zero;
            item.leftHandRotationOffset = isShield ? ShieldLeftHandRotation : Vector3.zero;
            item.baseDamage = damage;
            item.criticalDamageMultiplier = stats.Critical + (tier == Tier.Elvish && !isShield ? 1 : 0);
            item.Idle_Arm_Right_01 = "Right_Arm_Idle_01";
            item.Idle_Arm_Left_01 = "Left_Arm_Idle_01";
            item.Idle_TH = "TH_Idle_01";
            item.OH_Sword_Light_Attack_Right_01 = "OH_Sword_Light_Attack_Right_01";
            item.OH_Sword_Light_Attack_Right_02 = "OH_Sword_Light_Attack_Right_02";
            item.OH_Sword_Light_Attack_Left_01 = "OH_Sword_Light_Attack_Left_01";
            item.OH_Sword_Light_Attack_Left_02 = "OH_Sword_Light_Attack_Left_02";
            item.OH_Heavy_Attack_01 = "OH_Heavy_Attack_01";
            item.TH_Sword_Light_Attack_01 = "TH_Sword_Light_Attack_01";
            item.TH_Sword_Light_Attack_02 = "TH_Sword_Light_Attack_02";
            item.weapon_art = isShield ? "Parry_Parry_Right" : string.Empty;
            item.isSpellCaster = false;
            item.isFaithCaster = false;
            item.isPyroCaster = false;
            item.isMeleeWeapon = true;
            if (isNew) AssetDatabase.CreateAsset(item, itemPath);
            else EditorUtility.SetDirty(item);

            // Pickup: world loot.
            GameObject pickup = new GameObject("Pickup_Weapon_Melee_" + id) { tag = "Interactable" };
            SphereCollider trigger = pickup.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1f;
            WeaponPickup weaponPickup = pickup.AddComponent<WeaponPickup>();
            weaponPickup.radius = 0.6f;
            weaponPickup.interactableText = "Pick up item";
            weaponPickup.weapon = item;
            GameObject lootArt = (GameObject)PrefabUtility.InstantiatePrefab(artPrefab);
            lootArt.transform.SetParent(pickup.transform, false);
            SavePrefab(pickup, $"{folder}/Pickup_Weapon_Melee_{id}.prefab");

            return new Forged { Id = id, Type = type, ArtPrefab = artPrefab, Item = item };
        }

        private static Material MaterialVariant(Material common, string folder)
        {
            string path = $"{folder}/{common.name}.mat";
            Material variant = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (variant == null)
            {
                variant = new Material(common.shader);
                AssetDatabase.CreateAsset(variant, path);
                variant.parent = common;
            }
            else if (variant.parent != common)
            {
                variant.parent = common;
            }
            // Inherit everything (parenting keeps the creation defaults as overrides), then mirror the parent's
            // keyword/GI state, which the Standard shader relies on for normal maps and emission.
            variant.RevertAllPropertyOverrides();
            variant.shaderKeywords = common.shaderKeywords;
            variant.globalIlluminationFlags = common.globalIlluminationFlags;
            EditorUtility.SetDirty(variant);
            return variant;
        }

        private static Mesh SaveMesh(Mesh built, string path)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(built, path);
                return built;
            }
            existing.Clear();
            EditorUtility.CopySerialized(built, existing);
            existing.name = built.name;
            UnityEngine.Object.DestroyImmediate(built);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static GameObject SavePrefab(GameObject instance, string path)
        {
            try { return PrefabUtility.SaveAsPrefabAsset(instance, path); }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }

        // =================================================================== textures & materials

        private static Dictionary<Pattern, Texture2D[]> BuildTextures()
        {
            Dictionary<Pattern, Texture2D[]> result = new Dictionary<Pattern, Texture2D[]>();
            foreach (Pattern pattern in new[] { Pattern.Wood, Pattern.Stone, Pattern.Metal, Pattern.Leather })
            {
                int n = TextureSize;
                float[] height = new float[n * n];
                Color32[] albedo = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    SamplePattern(pattern, (float)x / n, (float)y / n, out float h, out float value);
                    height[y * n + x] = h;
                    byte c = (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
                    albedo[y * n + x] = new Color32(c, c, c, 255);
                }

                float strength = pattern == Pattern.Wood ? 4f : pattern == Pattern.Stone ? 8f : pattern == Pattern.Metal ? 2f : 6f;
                Color32[] normal = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = height[y * n + (x + 1) % n] - height[y * n + (x - 1 + n) % n];
                    float dy = height[((y + 1) % n) * n + x] - height[((y - 1 + n) % n) * n + x];
                    Vector3 nv = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                    normal[y * n + x] = new Color32((byte)((nv.x * 0.5f + 0.5f) * 255f), (byte)((nv.y * 0.5f + 0.5f) * 255f), (byte)((nv.z * 0.5f + 0.5f) * 255f), 255);
                }

                result[pattern] = new[]
                {
                    WriteTexture($"{TextureFolder}/{pattern}_Albedo.png", albedo, false),
                    WriteTexture($"{TextureFolder}/{pattern}_Normal.png", normal, true),
                };
            }
            return result;
        }

        private static void SamplePattern(Pattern pattern, float u, float v, out float h, out float value)
        {
            switch (pattern)
            {
                case Pattern.Wood: // grain runs along v (the weapon's length for box-projected side faces)
                {
                    float warp = Fbm(u, v, 3, 1, 4, 11);
                    float rings = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (u * 7f + warp * 2.5f));
                    float fibers = Fbm(u, v, 48, 3, 3, 12);
                    h = 0.55f * rings + 0.45f * fibers;
                    value = 0.68f + 0.32f * h;
                    break;
                }
                case Pattern.Stone:
                {
                    h = 0.8f * Fbm(u, v, 4, 4, 5, 21) + 0.2f * Noise(u, v, 64, 64, 22);
                    value = 0.62f + 0.5f * h;
                    if (Noise(u, v, 96, 96, 23) > 0.9f) value *= 0.7f;
                    break;
                }
                case Pattern.Metal: // fine brushing along v plus broad mottling
                {
                    float brushed = Fbm(u, v, 96, 2, 2, 31);
                    float mottle = Fbm(u, v, 4, 4, 4, 32);
                    h = 0.4f * brushed + 0.6f * mottle;
                    value = 0.8f + 0.14f * brushed + 0.16f * (mottle - 0.5f);
                    break;
                }
                default: // Leather
                {
                    h = 0.75f * Fbm(u, v, 12, 12, 4, 41) + 0.25f * Noise(u, v, 64, 64, 42);
                    value = 0.7f + 0.35f * h;
                    break;
                }
            }
        }

        private static Texture2D WriteTexture(string path, Color32[] pixels, bool isNormal)
        {
            Texture2D tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(FullPath(path), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !isNormal;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Dictionary<string, Material> BuildMaterials(Dictionary<Pattern, Texture2D[]> textures)
        {
            Shader standard = Shader.Find("Standard");
            Dictionary<string, Material> result = new Dictionary<string, Material>();
            foreach (MaterialDef def in MaterialDefs)
            {
                string path = $"{MaterialFolder}/{def.Name}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool isNew = mat == null;
                if (isNew) mat = new Material(standard);
                mat.shader = standard;
                mat.SetColor("_Color", def.Color);
                mat.SetFloat("_Metallic", def.Metallic);
                mat.SetFloat("_Glossiness", def.Smoothness);

                if (textures.TryGetValue(def.Pattern, out Texture2D[] maps))
                {
                    mat.SetTexture("_MainTex", maps[0]);
                    mat.SetTexture("_BumpMap", maps[1]);
                    mat.SetFloat("_BumpScale", 1f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                else
                {
                    mat.SetTexture("_MainTex", null);
                    mat.SetTexture("_BumpMap", null);
                    mat.DisableKeyword("_NORMALMAP");
                }

                if (def.Emission.maxColorComponent > 0f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", def.Emission);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.black);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                }

                if (isNew) AssetDatabase.CreateAsset(mat, path);
                else EditorUtility.SetDirty(mat);
                result[def.Name] = mat;
            }
            return result;
        }

        // Tileable value noise: lattice coordinates wrap at the given periods so textures repeat seamlessly.
        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        private static float Noise(float u, float v, int px, int py, int seed)
        {
            float x = u * px, y = v * py;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int ax = ((x0 % px) + px) % px, ay = ((y0 % py) + py) % py;
            int bx = (ax + 1) % px, by = (ay + 1) % py;
            float a = Mathf.Lerp(Hash(ax, ay, seed), Hash(bx, ay, seed), fx);
            float b = Mathf.Lerp(Hash(ax, by, seed), Hash(bx, by, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        private static float Fbm(float u, float v, int px, int py, int octaves, int seed)
        {
            float sum = 0f, amplitude = 0.5f, total = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += Noise(u, v, px, py, seed + o * 101) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
                px *= 2;
                py *= 2;
            }
            return sum / total;
        }

        // =================================================================== icons

        /// <summary>
        /// Renders icons with a hidden, self-owned camera + lights on an unused layer (no PreviewRenderUtility: a failed
        /// preview render can leave Unity's lighting override in a bad state and crash the Game view).
        /// </summary>
        private static void RenderIcons(List<Forged> forged)
        {
            int layer = FindFreeLayer();
            int mask = 1 << layer;
            Vector3 stage = new Vector3(0f, -5000f, 0f);
            List<UnityEngine.Object> temporaries = new List<UnityEngine.Object>();
            SceneLightIsolation sceneLights = null;
            bool fog = RenderSettings.fog;
            UnityEngine.Rendering.AmbientMode ambientMode = RenderSettings.ambientMode;
            Color ambientLight = RenderSettings.ambientLight;
            UnityEngine.Rendering.DefaultReflectionMode reflectionMode = RenderSettings.defaultReflectionMode;
            Texture customReflection = RenderSettings.customReflectionTexture;
            float reflectionIntensity = RenderSettings.reflectionIntensity;
            RenderTexture rt = null;
            try
            {
                sceneLights = new SceneLightIsolation(mask);
                RenderSettings.fog = false;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.32f, 0.32f, 0.36f);
                // Metals need something to reflect; use a neutral studio cubemap instead of the scene's sky.
                Cubemap studio = StudioCubemap();
                temporaries.Add(studio);
                RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = studio;
                RenderSettings.reflectionIntensity = 1f;

                GameObject camGo = new GameObject("WeaponForge Icon Camera") { hideFlags = HideFlags.HideAndDontSave };
                temporaries.Add(camGo);
                Camera cam = camGo.AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.cullingMask = mask;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 20f;
                cam.transform.rotation = Quaternion.identity; // looking down +Z
                AddIconLight(temporaries, mask, Quaternion.Euler(35f, -30f, 0f), 1.25f, new Color(1f, 0.97f, 0.92f));
                AddIconLight(temporaries, mask, Quaternion.Euler(-20f, 140f, 0f), 0.55f, new Color(0.8f, 0.85f, 1f));

                RenderTextureDescriptor desc = new RenderTextureDescriptor(IconSize, IconSize, RenderTextureFormat.ARGB32, 24)
                {
                    msaaSamples = 8,
                    sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear,
                };
                rt = new RenderTexture(desc) { hideFlags = HideFlags.HideAndDontSave };
                rt.Create();
                cam.targetTexture = rt;

                foreach (Forged f in forged)
                {
                    GameObject go = (GameObject)UnityEngine.Object.Instantiate(f.ArtPrefab);
                    go.hideFlags = HideFlags.HideAndDontSave;
                    temporaries.Add(go);
                    foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                    go.transform.position = stage;
                    go.transform.rotation = f.Type == WeaponType.Shield
                        ? Quaternion.Euler(8f, 202f, 0f)                              // face the camera, slight turn
                        : Quaternion.Euler(0f, 0f, -45f) * Quaternion.Euler(0f, 25f, 0f); // diagonal, tip to upper-right

                    Bounds bounds = go.GetComponentInChildren<Renderer>().bounds;
                    cam.transform.position = bounds.center - Vector3.forward * 5f;
                    cam.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.08f;
                    cam.Render();

                    RenderTexture previous = RenderTexture.active;
                    RenderTexture.active = rt;
                    Texture2D tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
                    tex.ReadPixels(new Rect(0, 0, IconSize, IconSize), 0, 0);
                    tex.Apply();
                    RenderTexture.active = previous;
                    UnityEngine.Object.DestroyImmediate(go);

                    string path = $"{IconFolder}/{f.Id}.png";
                    File.WriteAllBytes(FullPath(path), tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.SaveAndReimport();

                    f.Item.itemIcon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    EditorUtility.SetDirty(f.Item);
                }
            }
            finally
            {
                sceneLights?.Dispose();
                RenderSettings.fog = fog;
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientLight = ambientLight;
                RenderSettings.defaultReflectionMode = reflectionMode;
                RenderSettings.customReflectionTexture = customReflection;
                RenderSettings.reflectionIntensity = reflectionIntensity;
                foreach (UnityEngine.Object o in temporaries) if (o != null) UnityEngine.Object.DestroyImmediate(o);
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
            }
        }

        private static Cubemap StudioCubemap()
        {
            const int size = 32;
            Cubemap cube = new Cubemap(size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
            {
                float value = face == CubemapFace.PositiveY ? 0.95f : face == CubemapFace.NegativeY ? 0.25f : face == CubemapFace.NegativeZ ? 0.75f : 0.6f;
                Color[] pixels = new Color[size * size];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(value, value, value * 1.04f, 1f);
                cube.SetPixels(pixels, face);
            }
            cube.Apply();
            return cube;
        }

        private static void AddIconLight(List<UnityEngine.Object> temporaries, int mask, Quaternion rotation, float intensity, Color color)
        {
            GameObject go = new GameObject("WeaponForge Icon Light") { hideFlags = HideFlags.HideAndDontSave };
            go.transform.rotation = rotation;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
            light.cullingMask = mask;
            temporaries.Add(go);
        }

        private static int FindFreeLayer()
        {
            for (int i = 31; i >= 8; i--)
                if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) return i;
            throw new InvalidOperationException("No unused layer available for icon rendering.");
        }

        // =================================================================== utilities

        private static string FullPath(string assetPath) =>
            Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static int StableHash(string s)
        {
            unchecked
            {
                int h = (int)2166136261;
                foreach (char c in s) h = (h ^ c) * 16777619;
                return h;
            }
        }
    }
}
