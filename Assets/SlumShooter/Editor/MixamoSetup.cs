using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Turns the Mixamo downloads into game-ready people:
//   Mixamo/Characters/*.fbx  -> humanoid models with their textures and URP materials
//   Mixamo/Animations/*.fbx  -> humanoid clips (looping where needed, locked in place)
// then builds an Animator Controller (unarmed / rifle / pistol movement with strafing,
// reload and hit reactions on the upper body, death) and the Resources/HumanLibrary asset
// that CharacterRig uses. Clips are recognised from their file names, e.g. "Rifle Walk.fbx".
public static class MixamoSetup
{
    const string Root = "Assets/SlumShooter/Mixamo";
    const string CharDir = Root + "/Characters";
    const string AnimDir = Root + "/Animations";
    const string ControllerPath = Root + "/SlumCharacter.controller";
    const string LibraryPath = "Assets/SlumShooter/Resources/HumanLibrary.asset";

    static readonly string[] FemaleWords = { "woman", "women", "girl", "female", "lady", "kaya", "megan", "sophie", "jody", "claire", "amy", "olivia", "elizabeth", "maria", "jasmine", "leonard_f" };

    public static bool HasDownloads => Directory.Exists(CharDir) && Directory.GetFiles(CharDir, "*.fbx").Length > 0;

    [MenuItem("SlumShooter/Set up Mixamo characters", priority = 20)]
    public static void Run()
    {
        if (!HasDownloads) { Debug.LogWarning("[SlumShooter] No Mixamo characters found in " + CharDir); return; }
        AssetDatabase.Refresh();

        // ---- characters ----
        var models = new List<GameObject>();
        var female = new List<bool>();
        var femaleList = File.Exists(Root + "/female.txt") ? File.ReadAllLines(Root + "/female.txt").Select(l => l.Trim().ToLower()).ToList() : new List<string>();
        foreach (var file in Directory.GetFiles(CharDir, "*.fbx").Select(f => f.Replace('\\', '/')).OrderBy(f => f))
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(file);
            if (mi == null) continue;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.isReadable = false;
            mi.SaveAndReimport();
            string texDir = CharDir + "/" + Path.GetFileNameWithoutExtension(file) + "_Textures";
            if (!Directory.Exists(texDir))
            {
                Directory.CreateDirectory(texDir);
                if (mi.ExtractTextures(texDir)) { AssetDatabase.Refresh(); mi.SaveAndReimport(); }
            }
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(file);
            var animator = go != null ? go.GetComponent<Animator>() : null;
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                Debug.LogWarning("[SlumShooter] " + file + " did not become a humanoid; skipped.");
                continue;
            }
            string n = Path.GetFileNameWithoutExtension(file).ToLower();
            models.Add(go);
            female.Add(femaleList.Contains(n) || FemaleWords.Any(w => n.Contains(w)));
        }

        // ---- animations ----
        var clips = new Dictionary<string, AnimationClip>();
        if (Directory.Exists(AnimDir))
            foreach (var file in Directory.GetFiles(AnimDir, "*.fbx").Select(f => f.Replace('\\', '/')))
            {
                string role = Role(Path.GetFileNameWithoutExtension(file));
                if (role == null) { Debug.Log("[SlumShooter] Unused animation: " + file); continue; }
                var mi = (ModelImporter)AssetImporter.GetAtPath(file);
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                var defs = mi.defaultClipAnimations;
                bool loop = role != "Death" && role != "Hit" && role != "Reload" && role != "Jump" && role != "Fire";
                foreach (var c in defs)
                {
                    c.name = role;
                    c.loopTime = loop;
                    c.lockRootRotation = true;
                    c.lockRootHeightY = true;
                    c.lockRootPositionXZ = role != "Death";
                    c.keepOriginalOrientation = true;
                    c.keepOriginalPositionY = true;
                    c.keepOriginalPositionXZ = true;
                }
                mi.clipAnimations = defs;
                mi.SaveAndReimport();
                var clip = AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (clip != null && !clips.ContainsKey(role)) clips[role] = clip;
            }
        Debug.Log("[SlumShooter] Mixamo: " + models.Count + " characters (" + female.Count(f => f) + " female), clips: " + string.Join(", ", clips.Keys));

        var controller = BuildController(clips);

        Directory.CreateDirectory(Path.GetDirectoryName(LibraryPath));
        var lib = AssetDatabase.LoadAssetAtPath<HumanLibrary>(LibraryPath);
        if (lib == null) { lib = ScriptableObject.CreateInstance<HumanLibrary>(); AssetDatabase.CreateAsset(lib, LibraryPath); }
        lib.models = models.ToArray();
        lib.female = female.ToArray();
        lib.controller = controller;
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
    }

    // Which part a Mixamo file plays, from its name.
    static string Role(string fileName)
    {
        string n = fileName.ToLower().Replace("_", " ").Replace("-", " ");
        bool rifle = n.Contains("rifle"), pistol = n.Contains("pistol");
        if (n.Contains("dying") || n.Contains("death") || n.Contains("die")) return "Death";
        if (n.Contains("hit") || n.Contains("react")) return "Hit";
        if (n.Contains("reload")) return "Reload";
        if (n.Contains("fir") || n.Contains("shoot")) return "Fire";
        if (n.Contains("jump")) return "Jump";
        if (n.Contains("strafe")) return n.Contains("left") ? "StrafeLeft" : n.Contains("right") ? "StrafeRight" : null;
        string prefix = rifle ? "Rifle" : pistol ? "Pistol" : "";
        if (n.Contains("run") || n.Contains("sprint")) return prefix + "Run";
        if (n.Contains("walk")) return prefix + "Walk";
        if (n.Contains("idle") || n.Contains("aim")) return prefix + "Idle";
        return null;
    }

    static AnimationClip Get(Dictionary<string, AnimationClip> c, params string[] roles)
    {
        foreach (var r in roles) if (c.TryGetValue(r, out var clip)) return clip;
        return null;
    }

    static AnimatorController BuildController(Dictionary<string, AnimationClip> c)
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter("Forward", AnimatorControllerParameterType.Float);
        ac.AddParameter("Strafe", AnimatorControllerParameterType.Float);
        ac.AddParameter("Armed", AnimatorControllerParameterType.Int);
        ac.AddParameter("Reload", AnimatorControllerParameterType.Bool);
        ac.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
        ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);

        var sm = ac.layers[0].stateMachine;

        AnimatorState Locomotion(string name, string idle, string walk, string run)
        {
            var state = ac.CreateBlendTreeInController(name, out var tree, 0);
            tree.blendType = BlendTreeType.FreeformCartesian2D;
            tree.blendParameter = "Strafe";
            tree.blendParameterY = "Forward";
            var i = Get(c, idle, "RifleIdle", "Idle");
            var w = Get(c, walk, "RifleWalk", "Walk");
            var r = Get(c, run, "RifleRun", "Run");
            var sl = Get(c, "StrafeLeft");
            var sr = Get(c, "StrafeRight");
            if (i != null) tree.AddChild(i, Vector2.zero);
            if (w != null) { tree.AddChild(w, new Vector2(0, 1.6f)); tree.AddChild(w, new Vector2(0, -1.6f)); }
            if (r != null) tree.AddChild(r, new Vector2(0, 5f));
            if (sl != null) tree.AddChild(sl, new Vector2(-1.8f, 0));
            else if (w != null) tree.AddChild(w, new Vector2(-1.6f, 0));
            if (sr != null) tree.AddChild(sr, new Vector2(1.8f, 0));
            else if (w != null) tree.AddChild(w, new Vector2(1.6f, 0));
            // walking backwards = the walk clip played in reverse
            var ch = tree.children;
            for (int k = 0; k < ch.Length; k++) if (ch[k].position.y < -0.5f) ch[k].timeScale = -1f;
            tree.children = ch;
            state.writeDefaultValues = true;
            return state;
        }

        var unarmed = Locomotion("Unarmed", "Idle", "Walk", "Run");
        var rifle = Locomotion("Rifle", "RifleIdle", "RifleWalk", "RifleRun");
        var pistol = Locomotion("Pistol", "PistolIdle", "PistolWalk", "PistolRun");
        sm.defaultState = unarmed;

        void Armed(AnimatorState s, int value)
        {
            var t = sm.AddAnyStateTransition(s);
            t.AddCondition(AnimatorConditionMode.Equals, value, "Armed");
            t.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            t.canTransitionToSelf = false;
            t.hasExitTime = false;
            t.duration = 0.2f;
        }
        Armed(unarmed, 0); Armed(rifle, 1); Armed(pistol, 2);

        var deathClip = Get(c, "Death");
        if (deathClip != null)
        {
            var death = sm.AddState("Death");
            death.motion = deathClip;
            var t = sm.AddAnyStateTransition(death);
            t.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            t.canTransitionToSelf = false;
            t.hasExitTime = false;
            t.duration = 0.1f;
        }

        // Upper body: reload and hit reactions over whatever the legs are doing.
        var mask = new AvatarMask();
        foreach (AvatarMaskBodyPart p in System.Enum.GetValues(typeof(AvatarMaskBodyPart)))
        {
            if (p == AvatarMaskBodyPart.LastBodyPart) continue;
            bool upper = p == AvatarMaskBodyPart.Body || p == AvatarMaskBodyPart.Head || p == AvatarMaskBodyPart.LeftArm || p == AvatarMaskBodyPart.RightArm ||
                         p == AvatarMaskBodyPart.LeftFingers || p == AvatarMaskBodyPart.RightFingers;
            mask.SetHumanoidBodyPartActive(p, upper);
        }
        AssetDatabase.CreateAsset(mask, Root + "/UpperBody.mask");

        ac.AddLayer("UpperBody");
        var layers = ac.layers;
        layers[1].avatarMask = mask;
        layers[1].defaultWeight = 1f;
        layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
        ac.layers = layers;
        var up = ac.layers[1].stateMachine;
        var empty = up.AddState("Empty");
        empty.writeDefaultValues = false; // an empty override state must not reset the pose
        up.defaultState = empty;

        var reloadClip = Get(c, "Reload");
        if (reloadClip != null)
        {
            var reload = up.AddState("Reload");
            reload.motion = reloadClip;
            reload.writeDefaultValues = false;
            var tin = empty.AddTransition(reload);
            tin.AddCondition(AnimatorConditionMode.If, 0, "Reload");
            tin.hasExitTime = false; tin.duration = 0.15f;
            var tout = reload.AddTransition(empty);
            tout.AddCondition(AnimatorConditionMode.IfNot, 0, "Reload");
            tout.hasExitTime = false; tout.duration = 0.2f;
        }
        var hitClip = Get(c, "Hit");
        if (hitClip != null)
        {
            var hit = up.AddState("Hit");
            hit.motion = hitClip;
            hit.writeDefaultValues = false;
            hit.speed = 1.6f;
            var tin = up.AddAnyStateTransition(hit);
            tin.AddCondition(AnimatorConditionMode.If, 0, "Hit");
            tin.canTransitionToSelf = false;
            tin.hasExitTime = false; tin.duration = 0.05f;
            var tout = hit.AddTransition(empty);
            tout.hasExitTime = true; tout.exitTime = 0.7f; tout.duration = 0.2f;
        }
        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
        return ac;
    }
}
