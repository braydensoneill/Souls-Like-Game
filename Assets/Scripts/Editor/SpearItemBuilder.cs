using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Forge = BON.Editor.WeaponForge;
using Kit = BON.Editor.ForgeMeshKit;
using Tier = BON.Editor.WeaponForge.Tier;
using Object = UnityEngine.Object;

namespace BON.EditorTools
{
    public static class SpearItemBuilder
    {
        private const string Menu = "Tools/Spears/";
        private const string EquipMenu = Menu + "Equip Selected Spear (Play Mode)";
        private const string Icons = "Assets/Data/Interface/Icons/Weapons/Melee";
        private const string Label = "BON_SpearItemBuilder_v1";

        [MenuItem(Menu + "Build All Tiers")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Build spears in idle Edit Mode only.");
            if (!AssetDatabase.IsValidFolder(Icons)) throw new DirectoryNotFoundException(Icons);

            foreach (Tier tier in Enum.GetValues(typeof(Tier)))
            {
                try { BuildTier(tier); }
                catch (Exception error) { Debug.LogError($"{tier} spear: {error}"); }
            }
        }

        private static string Id(Tier tier) => (tier == Tier.Wood ? "Wooden" : tier.ToString()) + "_Spear";
        private static string Folder(Tier tier) => $"{Forge.Root}/{Id(tier)}";
        private static string ItemPath(Tier tier) => $"{Folder(tier)}/Item_Weapon_Melee_{Id(tier)}.asset";

        private static bool Generated(WeaponItem item) => item && Array.Exists(AssetDatabase.GetLabels(item), l => l == Label);

        private static void BuildTier(Tier tier)
        {
            string id = Id(tier), folder = Folder(tier), icon = $"{Icons}/{id}.png";
            string stem = "_Weapon_Melee_" + id;
            var existing = AssetDatabase.LoadAssetAtPath<WeaponItem>(ItemPath(tier));
            if (Generated(existing))
            {
                // Allow a later schema addition without regenerating art or changing GUIDs.
                SetAnimationFields(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
                Debug.Log($"Checked spear fields: {id}", existing);
                return;
            }
            if (Occupied(folder) || Occupied(icon))
                throw new IOException($"Refusing to overwrite existing output: {folder} or {icon}");

            var source = Load<WeaponItem>(Forge.ItemPath(tier, Forge.WeaponType.Greatsword));
            var palette = Array.ConvertAll(Palette(tier), name => Load<Material>($"{Forge.CommonFolder}/Materials/{name}.mat"));
            Scene scene = EditorSceneManager.NewPreviewScene();
            bool createdFolder = false, createdIcon = false;
            WeaponItem item = null;
            try
            {
                string guid = AssetDatabase.CreateFolder(Forge.Root, id);
                if (string.IsNullOrEmpty(guid) || AssetDatabase.GUIDToAssetPath(guid) != folder)
                    throw new IOException("Could not create " + folder);
                createdFolder = true;
                if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(folder, "Materials")))
                    throw new IOException("Could not create material folder");

                Mesh mesh = MakeMesh(tier, "Mesh" + stem, out int[] slots);
                AssetDatabase.CreateAsset(mesh, $"{folder}/{mesh.name}.asset");
                var materials = Array.ConvertAll(slots, slot => Variant(palette[slot], folder));
                GameObject art = Node("Art" + stem, scene);
                var model = Node("Model", scene, art.transform);
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                model.AddComponent<MeshRenderer>().sharedMaterials = materials;
                var visual = Save(art, folder);
                byte[] png = RenderIcon(scene, art, mesh.bounds);
                Object.DestroyImmediate(art);
                using (var stream = new FileStream(icon, FileMode.CreateNew, FileAccess.Write))
                {
                    createdIcon = true;
                    stream.Write(png, 0, png.Length);
                }
                AssetDatabase.ImportAsset(icon, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(icon);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();

                var root = Node("Object" + stem, scene);
                var pivot = Node("WeaponPivot", scene, root.transform).transform;
                pivot.localRotation = Forge.HandPivotRotation;
                var held = (GameObject)PrefabUtility.InstantiatePrefab(visual, pivot);
                var box = held.AddComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = Vector3.Max(mesh.bounds.size, new Vector3(.06f, 0, .06f));
                box.isTrigger = true;
                box.enabled = false;
                held.AddComponent<DamageCollider>().CurrentWeaponDamage = source.baseDamage;

                // Clone data only. No edits to the tier template, common materials or scene player.
                item = Object.Instantiate(source);
                item.name = "Item" + stem;
                item.itemName = id.Replace('_', ' ');
                item.description = "A faceted star caught between twin crescent fins.";
                item.modelPrefab = Save(root, folder);
                item.previewModel = null;
                item.itemIcon = Load<Sprite>(icon);
                item.inventoryCategory = InventoryCategory.Melee;
                item.isHeavy = item.isTwoHand = item.isMeleeWeapon = true;
                item.isLight = item.isShield = item.isOffHand = item.isBow = item.isUnarmed = false;
                SetAnimationFields(item);
                AssetDatabase.CreateAsset(item, ItemPath(tier));
                AssetDatabase.SetLabels(item, new[] { Label });
                AssetDatabase.SaveAssetIfDirty(item);

                var pickup = Node("Pickup" + stem, scene);
                pickup.tag = "Interactable";
                var trigger = pickup.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = 1f;
                var loot = pickup.AddComponent<WeaponPickup>();
                loot.radius = .6f;
                loot.interactableText = "Pick up item";
                loot.weapon = item;
                PrefabUtility.InstantiatePrefab(visual, pickup.transform);
                Save(pickup, folder);
                Debug.Log($"Created {item.itemName}", item);
            }
            catch
            {
                if (item && !EditorUtility.IsPersistent(item)) Object.DestroyImmediate(item);
                if (createdFolder) AssetDatabase.DeleteAsset(folder);
                if (createdIcon && !AssetDatabase.DeleteAsset(icon)) File.Delete(icon);
                throw;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static bool Occupied(string path) => Directory.Exists(path) || File.Exists(path) || File.Exists(path + ".meta");

        private static T Load<T>(string path) where T : Object
        {
            T value = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!value) throw new FileNotFoundException($"Missing {typeof(T).Name}: {path}");
            return value;
        }

        private static void SetAnimationFields(WeaponItem item)
        {
            item.isSpear = true;
            item.Idle_TH = "SP_Idle";
            item.TH_Sword_Light_Attack_01 = "SP_Light_01";
            item.TH_Sword_Light_Attack_02 = "SP_Light_02";
            item.TH_Sword_Light_Attack_03 = "SP_Light_03";
            item.TH_Heavy_Attack_01 = "SP_Heavy";
            EditorUtility.SetDirty(item);
        }

        private static GameObject Node(string name, Scene scene, Transform parent = null)
        {
            var node = new GameObject(name);
            SceneManager.MoveGameObjectToScene(node, scene);
            if (parent) node.transform.SetParent(parent, false);
            return node;
        }

        private static GameObject Save(GameObject root, string folder)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{root.name}.prefab");
            if (!prefab) throw new IOException("Could not save " + root.name);
            return prefab;
        }

        private static string[] Palette(Tier tier) => tier switch
        {
            Tier.Wood => new[] { "Wood_Light", "Wood_Dark", "Cloth_Wrap", "Wood_Haft", "Iron_Dark" },
            Tier.Stone => new[] { "Stone_Flint", "Rawhide", "Leather_Brown", "Wood_Haft", "Bone" },
            Tier.Bronze => new[] { "Bronze", "Bronze_Dark", "Leather_Brown", "Wood_Dark", "Verdigris" },
            Tier.Iron => new[] { "Iron", "Iron_Dark", "Leather_Brown", "Wood_Haft", "Brass" },
            Tier.Steel => new[] { "Steel", "Steel_Black", "Leather_Black", "Wood_Dark", "Brass" },
            Tier.Elvish => new[] { "Mithril", "Elven_Gold", "Leather_Green", "Wood_Pale", "Elven_Gem" },
            _ => throw new ArgumentOutOfRangeException(nameof(tier))
        };

        private static Material Variant(Material common, string folder)
        {
            var variant = new Material(common.shader);
            AssetDatabase.CreateAsset(variant, $"{folder}/Materials/{common.name}.mat");
            variant.parent = common;
            variant.RevertAllPropertyOverrides();
            variant.shaderKeywords = common.shaderKeywords;
            variant.globalIlluminationFlags = common.globalIlluminationFlags;
            EditorUtility.SetDirty(variant);
            AssetDatabase.SaveAssetIfDirty(variant);
            return variant;
        }

        private static Mesh MakeMesh(Tier tier, string name, out int[] slots)
        {
            var kit = new Kit();
            int facets = tier == Tier.Stone ? 5 : tier == Tier.Elvish ? 10 : 8;
            void Form(int slot, params Vector2[] points) => kit.Lathe(slot, points, facets, Matrix4x4.identity, false);
            Form(Kit.Haft, new(0,-.66f), new(.022f,-.64f), new(.019f,1.02f), new(0,1.04f));
            Form(Kit.Grip, new(.019f,-.17f), new(.027f,-.15f), new(.027f,.23f), new(.019f,.25f));
            foreach (float y in new[] { -.62f, -.15f, .23f, .88f, .96f })
                Form(Kit.Fitting, new(.018f,y-.03f), new(.035f,y-.02f), new(.035f,y+.02f), new(.018f,y+.03f));
            Form(Kit.Accent, new(0,-.75f), new(.046f,-.68f), new(.02f,-.63f));
            Form(Kit.Primary, new(.02f,.97f), new(.065f,1.06f), new(.025f,1.13f), new(.074f,1.22f), new(0,1.55f));
            // Split celestial crest with negative space around the central jewel.
            float spread = tier == Tier.Elvish ? .15f : .12f;
            foreach (int side in new[] { -1, 1 })
            {
                var pose = Matrix4x4.TRS(new Vector3(side * .026f,1f,0), Quaternion.Euler(0,0,-side * 24), Vector3.one);
                kit.Lathe(Kit.Fitting, new Vector2[] { new(.014f,0), new(.032f,.12f), new(0,spread * 1.8f) }, 5, pose, false);
            }
            kit.Sphere(Kit.Accent, Matrix4x4.TRS(new Vector3(0,1.115f,0), Quaternion.identity, new Vector3(.052f,.08f,.056f)), 6, false);
            return kit.ToMesh(name, out slots);
        }

        private static byte[] RenderIcon(Scene scene, GameObject art, Bounds bounds)
        {
            const int size = 256;
            var camera = Node("Icon camera", scene).AddComponent<Camera>();
            camera.enabled = false;
            camera.scene = scene;
            camera.orthographic = true;
            camera.aspect = 1;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            art.transform.rotation = Quaternion.Euler(0, 0, -45) * Quaternion.Euler(0, 25, 0);
            camera.transform.position = art.transform.TransformPoint(bounds.center) + Vector3.back * 4;
            camera.orthographicSize = bounds.size.y * .42f;
            var light = Node("Icon key", scene).AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(35, -30, 0);
            light.intensity = 1.4f;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                return tex.EncodeToPNG();
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(tex);
            }
        }

        private static WeaponItem SelectedSpear()
        {
            var item = Selection.activeObject as WeaponItem;
            if (!Generated(item) || !item.isTwoHand || !item.isMeleeWeapon || !item.modelPrefab) return null;
            string path = AssetDatabase.GetAssetPath(item);
            foreach (Tier tier in Enum.GetValues(typeof(Tier)))
                if (path == ItemPath(tier)) return item;
            return null;
        }

        [MenuItem(EquipMenu, true)]
        private static bool CanEquip() => EditorApplication.isPlaying && EditorApplication.isPlayingOrWillChangePlaymode && SelectedSpear();

        [MenuItem(EquipMenu)]
        private static void Equip()
        {
            if (!CanEquip()) return;
            var players = Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None);
            if (players.Length != 1 || !Application.IsPlaying(players[0]) || !players[0].isActiveAndEnabled ||
                !players[0].didStart || !players[0].unarmedWeapon || !players[0].GetComponentInChildren<PlayerWeaponSlotManager>() ||
                !players[0].TryGetComponent(out PlayerManager player) || player.isInteracting || player.isBlocking || player.isAirborne)
            {
                Debug.LogWarning("Equip requires one initialized, idle player in Play Mode.");
                return;
            }
            var inventory = players[0];
            var item = SelectedSpear();
            // Older scenes may only own the displaced equipment through active slots.
            foreach (var weapon in new[] { inventory.rightWeapon, inventory.leftWeapon, item })
                if (weapon && !weapon.isUnarmed && !inventory.weaponsInventory.Contains(weapon))
                    inventory.AddItem(weapon);
            inventory.EquipWeapon(item, false);
        }
    }
}