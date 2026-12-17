using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BON.Editor
{
    public static class PlayerComboSetup
    {
        private const string LibraryPath = "Assets/Resources/PlayerCombos.asset";
        private const string ControllerPath = "Assets/Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller";

        [MenuItem("Tools/Player/Build Player Combos")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Build player combos in Edit Mode.");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (!controller || !controller.parameters.Any(p => p.name == "AttackSpeed" && p.type == AnimatorControllerParameterType.Float))
                throw new InvalidOperationException($"Missing controller or AttackSpeed float: {ControllerPath}");
            var machine = controller.layers.Single(l => l.name == "Override").stateMachine;
            var states = machine.states.ToDictionary(s => s.state.name, s => s.state);
            var empty = states["Empty"];
            var library = AssetDatabase.LoadMainAssetAtPath(LibraryPath) as PlayerComboLibrary;
            bool create = !library;
            if (create)
            {
                // CreateAsset replaces an existing file, even if it failed to import.
                if (File.Exists(LibraryPath) || !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(LibraryPath)))
                    throw new InvalidOperationException($"Refusing to replace {LibraryPath}.");
                library = ScriptableObject.CreateInstance<PlayerComboLibrary>();
            }

            try
            {
                if (create) SetDefaults(library, states);
                // Validate the entire plan first. Never replace a motion, rewrite
                // an event, prune a state or regenerate an existing library.
                var additions = new List<AnimationClip>();
                var names = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
                var originals = controller.animationClips;
                foreach (var clip in Steps(library))
                {
                    if (!clip) throw new InvalidOperationException("Missing PlayerCombos step clip.");
                    string name = clip.name;
                    ValidateName(name);
                    if (names.TryGetValue(name, out var previous))
                    {
                        if (previous != clip) throw new InvalidOperationException($"Different combo clips named {name}.");
                        continue;
                    }
                    names.Add(name, clip);
                    if (originals.Any(c => c && c != clip && string.Equals(c.name, name, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException($"Ambiguous controller clip name: {name}.");
                    float ready = ValidateClip(clip);
                    if (states.TryGetValue(name, out var state))
                    {
                        if (state.motion != clip || !state.speedParameterActive || state.speedParameter != "AttackSpeed" ||
                            !state.transitions.Any(t => t.destinationState == empty && !t.mute && t.hasExitTime &&
                                t.conditions.Length == 0 && t.exitTime * clip.length > ready))
                            throw new InvalidOperationException($"Override.{name} conflicts with the clip, AttackSpeed or timed Empty exit. Existing state preserved.");
                        continue;
                    }
                    if (states.Keys.Any(key => string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) ||
                        machine.stateMachines.Any(m => string.Equals(m.stateMachine.name, name, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException($"Override name collision: {name}.");
                    additions.Add(clip);
                }

                foreach (var clip in additions)
                {
                    var state = machine.AddState(clip.name);
                    state.motion = clip;
                    state.speedParameter = "AttackSpeed";
                    state.speedParameterActive = true;
                    var exit = state.AddTransition(empty);
                    exit.hasExitTime = true;
                    exit.exitTime = 1f;
                    exit.hasFixedDuration = true;
                    exit.duration = .1f;
                    EditorUtility.SetDirty(state);
                    EditorUtility.SetDirty(exit);
                }
                if (additions.Count > 0)
                {
                    EditorUtility.SetDirty(machine);
                    EditorUtility.SetDirty(controller);
                    AssetDatabase.SaveAssetIfDirty(controller);
                }
                if (create) AssetDatabase.CreateAsset(library, LibraryPath);
                else AssetDatabase.SaveAssetIfDirty(library);
                Debug.Log($"Validated {names.Count} player combo clips; added {additions.Count} states.", library);
            }
            finally
            {
                if (create && !EditorUtility.IsPersistent(library)) UnityEngine.Object.DestroyImmediate(library);
            }
        }

        [MenuItem("Tools/Player/Import Fivefold Combos")]
        public static void ImportFivefold()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Use Edit Mode.");
            var library = AssetDatabase.LoadAssetAtPath<PlayerComboLibrary>(LibraryPath);
            if (!library) throw new InvalidOperationException("Build Player Combos first.");
            AnimationClip[] Import(string prefix)
            {
                var clips = new List<AnimationClip>();
                for (int i = 1; ; i++)
                {
                    string id = prefix + i;
                    string path = "Assets/MotionPrototype/Fivefold/" + id + ".fbx";
                    if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) break;
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    importer.animationCompression = ModelImporterAnimationCompression.Off;
                    var take = importer.defaultClipAnimations.Single();
                    take.name = id;
                    take.loopTime = take.lockRootPositionXZ = false;
                    take.lockRootHeightY = take.lockRootRotation = true;
                    // Kestrel to Art_Player: measured planted sole below the root plane.
                    // Unity subtracts this value. Keep the same offset at every chain link.
                    take.heightOffset = -.036f;
                    take.keepOriginalPositionXZ = take.keepOriginalPositionY = take.keepOriginalOrientation = true;
                    AnimationEvent Mark(string function, float phase) => new AnimationEvent { functionName = function, time = phase };
                    take.events = new[] { Mark("OpenDamageCollider", .34f), Mark("CanRotate", .34f),
                        Mark("DrainStaminaLightAttack", .38f), Mark("StopRotation", .48f),
                        Mark("CloseDamageCollider", .64f), Mark("EnableCombo", .64f), Mark("DisableCombo", .94f) };
                    importer.clipAnimations = new[] { take };
                    importer.SaveAndReimport();
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                    if (!clip || clip.averageSpeed.z <= 0 || Mathf.Abs(clip.averageSpeed.x) > .1f)
                        throw new InvalidOperationException("Expected forward travel: " + id);
                    ValidateClip(clip);
                    clips.Add(clip);
                }
                return clips.ToArray();
            }
            var right = Import("K_OH_R");
            var left = Import("K_OH_L");
            if (right.Length < 5 || right.Length != left.Length)
                throw new InvalidOperationException("Missing Fivefold one-handed steps.");
            var r = library.sequences.Single(s => s.itemOpener == "OH_Sword_Light_Attack_Right_01");
            var l = library.sequences.Single(s => s.itemOpener == "OH_Sword_Light_Attack_Left_01");
            Undo.RecordObject(library, "Install Fivefold player combos");
            r.steps = right;
            l.steps = left;
            EditorUtility.SetDirty(library);
            Build();
        }

        [MenuItem("Tools/Player/Import Dual Wield Combo")]
        public static void ImportDualCombo()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Use Edit Mode.");
            const string path = "Assets/MotionPrototype/DualWield_Combo.fbx";
            var library = AssetDatabase.LoadAssetAtPath<PlayerComboLibrary>(LibraryPath);
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (!library || !importer) throw new InvalidOperationException("Missing PlayerCombos or " + path);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            // Source frames at 60 Hz. Overlap the outgoing tail and the next 15% trim.
            // Each press has exactly one cost, one damaging hand and one link window.
            var slices = new[] {
                (start: 25, end: 90, open: 62, close: 69, link: 78, left: false),
                (start: 68, end: 135, open: 101, close: 121, link: 121, left: true),
                (start: 105, end: 215, open: 148, close: 166, link: 166, left: false)
            };
            var takes = new List<ModelImporterClipAnimation>();
            string Name(int i, bool left) => $"DualWield_Attack_{i+1:00}_{(left ? "L" : "R")}";
            for (int i=0; i<slices.Length; i++)
            foreach (bool left in new[] { false, true })
            {
                var part = slices[i];
                var take = importer.defaultClipAnimations.Single();
                if (take.lastFrame < part.end) throw new InvalidOperationException("Expected the 219-frame combo take.");
                take.name = Name(i,left);
                take.firstFrame = part.start;
                take.lastFrame = part.end;
                take.mirror = left != part.left;
                take.loopTime = take.lockRootPositionXZ = false;
                take.lockRootRotation = take.lockRootHeightY = true;
                // Do not crossfade between absolute offsets from the original long take.
                take.keepOriginalPositionXZ = false;
                take.keepOriginalOrientation = take.keepOriginalPositionY = true;
                AnimationEvent At(string fn, int frame) => new AnimationEvent {
                    functionName = fn, time = (frame-part.start)/(float)(part.end-part.start)
                };
                take.events = new[] { At("OpenDamageCollider",part.open), At("CanRotate",part.open),
                    At("DrainStaminaLightAttack",part.open+1), At("StopRotation",part.open+6),
                    At("CloseDamageCollider",part.close), At("EnableCombo",part.link), At("DisableCombo",part.end-2) };
                takes.Add(take);
            }
            importer.clipAnimations = takes.ToArray();
            importer.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(c=>!c.name.StartsWith("__preview__")).ToDictionary(c=>c.name);
            var pairs = new PlayerComboLibrary.DualPair[slices.Length];
            for (int i=0; i<pairs.Length; i++)
            {
                var pair = new PlayerComboLibrary.DualPair { right=clips[Name(i,false)], left=clips[Name(i,true)] };
                foreach (var clip in new[] {pair.right,pair.left})
                {
                    ValidateClip(clip);
                    if (Mathf.Abs(clip.frameRate-60f)>.01f || clip.averageSpeed.z<=0)
                        throw new InvalidOperationException("Unexpected rate or root travel: "+clip.name);
                }
                pairs[i]=pair;
            }
            Undo.RecordObject(library, "Install Dual Wield Combo");
            library.dualPairs = pairs;
            EditorUtility.SetDirty(library);
            Build();
        }

        private static void SetDefaults(PlayerComboLibrary library, Dictionary<string, AnimatorState> states)
        {
            AnimationClip Clip(string name)
            {
                if (!states.TryGetValue(name, out var state) || !(state.motion is AnimationClip clip) || clip.name != name)
                    throw new InvalidOperationException($"Expected matching clip on Override.{name}.");
                return clip;
            }

            PlayerComboLibrary.Sequence Sequence(bool loop, bool chainHeld, params string[] names) =>
                new PlayerComboLibrary.Sequence { itemOpener = names[0], loop = loop, chainHeld = chainHeld, steps = names.Select(Clip).ToArray() };

            library.sequences = new[]
            {
                Sequence(true, true, "OH_Sword_Light_Attack_Right_01", "OH_Sword_Light_Attack_Right_02"),
                Sequence(true, true, "OH_Sword_Light_Attack_Left_01", "OH_Sword_Light_Attack_Left_02"),
                Sequence(true, true, "TH_Sword_Light_Attack_01", "TH_Sword_Light_Attack_02"),
                Sequence(true, true, "SP_Light_01", "SP_Light_02", "SP_Light_03")
            };
            library.dualPairs = new[]
            {
                new PlayerComboLibrary.DualPair { right = Clip("DW_Right"), left = Clip("DW_Left") },
                new PlayerComboLibrary.DualPair { right = Clip("DW_Right_02"), left = Clip("DW_Left_02") }
            };
        }

        private static IEnumerable<AnimationClip> Steps(PlayerComboLibrary library)
        {
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!(library.sequences?.Length > 0) || !(library.dualPairs?.Length > 0))
                throw new InvalidOperationException("PlayerCombos needs sequences and dual pairs.");
            foreach (var sequence in library.sequences)
            {
                if (sequence == null || !(sequence.steps?.Length > 0))
                    throw new InvalidOperationException("Empty player combo sequence.");
                ValidateName(sequence.itemOpener);
                if (!keys.Add(sequence.itemOpener)) throw new InvalidOperationException($"Duplicate item opener: {sequence.itemOpener}.");
                foreach (var clip in sequence.steps) yield return clip;
            }
            foreach (var pair in library.dualPairs)
            {
                if (pair == null || !pair.right || !pair.left || pair.right == pair.left)
                    throw new InvalidOperationException("Each dual pair needs distinct right and left clips.");
                yield return pair.right;
                yield return pair.left;
            }
        }

        private static void ValidateName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Trim() != name || name.Any(char.IsControl) ||
                name.IndexOfAny(new[] { '.', '/', '\\' }) >= 0 || string.Equals(name, "Empty", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Invalid short combo state name: '{name}'.");
        }

        private static float ValidateClip(AnimationClip clip)
        {
            string path = AssetDatabase.GetAssetPath(clip);
            if (!(path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) || clip.legacy || clip.isLooping ||
                !clip.isHumanMotion || !(clip.length > 0f) || !(clip.frameRate > 0f))
                throw new InvalidOperationException($"Expected a non-looping humanoid animation: {clip.name}.");
            var events = AnimationUtility.GetAnimationEvents(clip);
            float TimeOf(string function)
            {
                var matches = events.Where(e => e.functionName == function).ToArray();
                if (matches.Length != 1) throw new InvalidOperationException($"{clip.name} needs exactly one {function}.");
                return matches[0].time;
            }
            float open = TimeOf("OpenDamageCollider"), close = TimeOf("CloseDamageCollider");
            float enable = TimeOf("EnableCombo"), disable = TimeOf("DisableCombo");
            if (!(open < close && close <= enable && enable < disable && enable < clip.length) ||
                events.Any(e => !(e.time >= .07f * 1.5f + 1f / clip.frameRate && e.time <= clip.length + .0001f)))
                throw new InvalidOperationException($"{clip.name}: leave blend time, then open < close <= enable < disable within the clip.");
            return enable;
        }
    }
}