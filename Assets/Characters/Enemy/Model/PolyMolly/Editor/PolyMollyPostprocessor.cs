// PolyMollyPostprocessor.cs — Poly Molly → Unity import helper (Editor only, Unity 2021.3+ / Unity 6).
// Drop the Poly Molly Unity pack into Assets/. For every <name>.pm.json next to a model (<name>.fbx or <name>.glb):
//   * palette PNGs: point filter, no mipmaps, clamp, uncompressed, sRGB (colours stay exact, no bleeding)
//   * FBX: Convert Units on, scale 1 → 1 m = 1 unit; no tangents/cameras/lights/animation; after import the
//     size is measured and compared with size_m from the sidecar (a wrong unit is corrected once, then logged)
//   * material <name>_pm_palette.mat (URP Lit / HDRP Lit / Standard, whichever pipeline is active) with the palette
//     as base map (+ emission palette for night lights); the FBX's embedded "pm_palette" material is remapped to it
//   * <name>.prefab (variant of the model): BoxCollider / CapsuleCollider children "col_*", empty "socket_*" transforms
//   * moving parts (pm.json "parts", schema 3): the part's own child (origin at the hinge / axle) gets a PolyMollyPart
//     (PolyMolly/Runtime/PolyMollyPart.cs: SetOpen(0..1), SetAmount, Spin); a part with "parent" is looked up under that
//     transform (a front wheel under its steering pivot, an empty transform); axis mirrored like the sockets, degrees
//   * rigged character (pm.json "rig", FBX pack): animation on, Rig › Animation Type = Humanoid with an avatar built
//     from the pm.json bone map (Poly Molly part → file bone → HumanBodyBones) and the imported skeleton. Two passes:
//     the first import is Generic (that is when the skeleton exists), Build() then writes the humanDescription and
//     reimports as Humanoid; the test clips (one FBX take each) loop where they should and keep the root in the pose.
// pm.json schema 1 and 2 both work (2 adds displayName, category, family, kit, tags, description, recipeVersion, params:
// docs/altyapi/pm-json.md); a wrapped-photo pack ("wrapped", GLB only) keeps glTFast's material with its embedded texture.
// Positions in the sidecar are glTF space (right-handed, +Y up, +Z front). Unity's FBX importer and glTFast both
// mirror X, so the helper maps (x, y, z) → (-x, y, z) — and checks it against the imported bounds.
// Menu: Tools › Poly Molly › Rebuild prefabs (also runs once per session for packs that have no prefab yet).
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PolyMolly.EditorTools
{
    [Serializable] public class PmCollider { public string type; public string name; public Vector3 center; public Vector3 size; public float radius; public float height; public string axis; public Quaternion rotation; }
    [Serializable] public class PmSocket { public string name; public Vector3 position; }
    /// <summary>pm.json schema 3: a moving part in glTF space (axis, origin; min / max / open in radians or metres)</summary>
    [Serializable] public class PmPart { public string node; public string part; public string kind; public Vector3 axis; public Vector3 origin; public float min; public float max; public float open; public float radius; public string param; public string parent; }
    [Serializable] class PmPartData { public string kind; public Vector3 axis; public float min; public float max; public float open; public float radius; public string part; public string param; }
    [Serializable] public class PmMaterial { public string name; public string baseMap; public string emissionMap; public string metallicRoughnessMap; public float roughness; public float metallic; public float emissionStrength; }
    /// <summary>see-through glass (pm.json glassMaterial, 2026-11-20): the FBX's "pm_glass" sub-material → a transparent palette material</summary>
    [Serializable] public class PmGlass { public string name; public float alpha; }
    [Serializable] public class PmRigBone { public string part; public string bone; public string human; }
    [Serializable] public class PmRig { public string convention; public string root; public string avatar; public string[] clips; public string[] once; public PmRigBone[] bones; }
    [Serializable] public class PmFile
    {
        public string schema; public string name; public string model; public string format; public string units;
        public Vector3 size_m; public Vector3 bounds_min; public Vector3 bounds_max; public int tris;
        public PmMaterial material; public PmGlass glassMaterial; public PmCollider[] colliders; public PmSocket[] sockets; public PmPart[] parts;
        public string recipe; public string version; public string hash;
        public PmRig rig;
        // pm.json schema 2 (polymolly.unity/2): the item's facts for a game's own data (ItemData etc.); a schema 1 file leaves them empty.
        // params (the recipe settings) stay in the JSON: JsonUtility has no dictionaries, read them with any JSON parser.
        public string displayName; public string category; public string family; public string kit; public string[] kits; public string[] tags;
        public string description; public string recipeVersion; public string pivot;
    }

    public class PolyMollyPostprocessor : AssetPostprocessor
    {
        public const string SidecarExt = ".pm.json";
        static readonly HashSet<string> Busy = new HashSet<string>();
        static readonly HashSet<string> Queued = new HashSet<string>();
        public static readonly List<string> Log = new List<string>();

        static string Sidecar(string modelPath) => Path.ChangeExtension(modelPath, null) + SidecarExt;
        static bool IsModel(string p) { var e = Path.GetExtension(p).ToLowerInvariant(); return e == ".fbx" || e == ".glb" || e == ".gltf"; }
        static string Dir(string p) => (Path.GetDirectoryName(p) ?? "").Replace('\\', '/');
        static bool HasSidecar(string dir) => Directory.Exists(dir) && Directory.GetFiles(dir, "*" + SidecarExt).Length > 0;
        static bool IsPalette(string p)
        {
            var f = Path.GetFileName(p).ToLowerInvariant();
            if (!f.EndsWith(".png") || !f.Contains("palette")) return false;
            var d = Dir(p);
            return HasSidecar(d) || (d.EndsWith(".fbm") && HasSidecar(Dir(d)));   // .fbm = textures Unity extracts from an FBX
        }

        // ---------------------------------------------------------------- import settings
        void OnPreprocessTexture()
        {
            if (!IsPalette(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = !assetPath.ToLowerInvariant().EndsWith("_orm.png");
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Point;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaSource = TextureImporterAlphaSource.None;
        }

        void OnPreprocessModel()
        {
            if (!File.Exists(Sidecar(assetPath))) return;
            if (!(assetImporter is ModelImporter mi)) return;
            bool first = string.IsNullOrEmpty(mi.userData) || !mi.userData.Contains("polymolly");
            if (first)
            {
                mi.useFileScale = true;            // FBX UnitScaleFactor 100 (metres) → file scale 1
                mi.globalScale = 1f;
                mi.userData = "polymolly:scale-ok";
            }
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            if (IsRigged(ReadQuiet(Sidecar(assetPath))))
            {
                // pass 1 Generic (the skeleton exists only after an import); Build() adds the humanDescription → Humanoid
                mi.importAnimation = true;
                mi.animationType = HumanReady(mi) ? ModelImporterAnimationType.Human : ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.optimizeGameObjects = false;
            }
            else
            {
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
            }
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(Dir(assetPath), Path.GetFileNameWithoutExtension(assetPath)));
            if (mat != null) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "pm_palette"), mat);
            var gmat = AssetDatabase.LoadAssetAtPath<Material>(GlassMaterialPath(Dir(assetPath), Path.GetFileNameWithoutExtension(assetPath)));
            if (gmat != null) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "pm_glass"), gmat);
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var p in imported.Concat(moved))
            {
                if (p.EndsWith(SidecarExt)) Queue(p);
                else if (IsModel(p) && File.Exists(Sidecar(p))) Queue(Sidecar(p));
            }
        }

        static void Queue(string sidecar)
        {
            if (Busy.Contains(sidecar) || !Queued.Add(sidecar)) return;
            EditorApplication.delayCall += () => { Queued.Remove(sidecar); try { Build(sidecar); } catch (Exception e) { Debug.LogException(e); } };
        }

        [InitializeOnLoadMethod]
        static void ScanOncePerSession()
        {
            if (SessionState.GetBool("polymolly.scanned", false)) return;
            SessionState.SetBool("polymolly.scanned", true);
            EditorApplication.delayCall += () =>
            {
                foreach (var s in AllSidecars())
                {
                    var pm = Read(s);
                    if (pm != null && !File.Exists($"{Dir(s)}/{pm.name}.prefab")) Queue(s);
                }
            };
        }

        [MenuItem("Tools/Poly Molly/Rebuild prefabs")]
        public static void RebuildAll() { foreach (var s in AllSidecars()) Build(s); }

        public static IEnumerable<string> AllSidecars() =>
            Directory.GetFiles("Assets", "*" + SidecarExt, SearchOption.AllDirectories).Select(p => p.Replace('\\', '/'));

        /// <summary>A pack's &lt;name&gt;.pm.json (schema 1 or 2) as a PmFile, or null: for editor scripts that make the game's own assets from it.</summary>
        public static PmFile Load(string sidecar) => ReadQuiet(sidecar);

        static PmFile Read(string sidecar)
        {
            try { return JsonUtility.FromJson<PmFile>(File.ReadAllText(sidecar)); }
            catch (Exception e) { Debug.LogWarning($"[Poly Molly] can't read {sidecar}: {e.Message}"); return null; }
        }

        static PmFile ReadQuiet(string sidecar)
        {
            try { return File.Exists(sidecar) ? JsonUtility.FromJson<PmFile>(File.ReadAllText(sidecar)) : null; }
            catch (Exception) { return null; }
        }

        static string MaterialPath(string dir, string name) => $"{dir}/{name}_pm_palette.mat";
        static string GlassMaterialPath(string dir, string name) => $"{dir}/{name}_pm_glass.mat";

        // ---------------------------------------------------------------- rig (Humanoid)
        public const int MinHumanBones = 15;   // Unity's required human bones
        static bool IsRigged(PmFile pm) => pm != null && pm.format == "fbx" && pm.rig != null && pm.rig.bones != null && pm.rig.bones.Length > 0;
        static bool HumanReady(ModelImporter mi) => mi.humanDescription.human != null && mi.humanDescription.human.Length >= MinHumanBones;
        static readonly string[] StaticClips = { "tpose", "relaxed" };   // poses; every other code clip loops (idle, wave, walk, run, sit, carry, chop)
        /// <summary>A clip loops unless it is a static pose or a library clip that plays once (pm.json rig.once: jump start, sit down …)</summary>
        static bool Loops(string name, PmFile pm) => !StaticClips.Contains(name) && !(pm?.rig?.once?.Contains(name) ?? false);

        /// <summary>The file's clips with the pack's settings: every clip loops except the static poses; root motion baked into the pose.</summary>
        static ModelImporterClipAnimation[] ClipSettings(ModelImporter importer, PmFile pm)
        {
            var clips = importer.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.loopTime = Loops(c.name, pm);
                c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = true;      // bake into pose
                c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true;
            }
            return clips;
        }
        /// <summary>The importer's clips are the file's (names, in order) with the pack's settings (loops): an older pack's
        /// import (same file name) is brought up to date</summary>
        static bool SameClips(ModelImporter importer, PmFile pm)
        {
            var cur = importer.clipAnimations; var a = cur.Select(c => c.takeName).ToArray(); var b = importer.defaultClipAnimations.Select(c => c.takeName).ToArray();
            return a.SequenceEqual(b) && cur.All(c => c.loopTime == Loops(c.takeName, pm));
        }

        /// <summary>Humanoid avatar from the pm.json bone map and the skeleton of the (Generic) first import; reimports once.
        /// Returns a log line.</summary>
        static string EnsureHumanoid(ModelImporter importer, string modelPath, PmFile pm, ref GameObject model)
        {
            var missing = new List<string>();
            if (importer.animationType != ModelImporterAnimationType.Human || !HumanReady(importer))
            {
                var all = model.GetComponentsInChildren<Transform>(true);
                var names = new HashSet<string>(all.Select(t => t.name));
                var human = new List<HumanBone>();
                foreach (var b in pm.rig.bones)
                {
                    if (!names.Contains(b.bone)) { missing.Add(b.bone); continue; }
                    if (!Enum.TryParse(b.human, out HumanBodyBones hb) || hb == HumanBodyBones.LastBone) { missing.Add(b.human); continue; }
                    human.Add(new HumanBone { boneName = b.bone, humanName = HumanTrait.BoneName[(int)hb], limit = new HumanLimit { useDefaultValues = true } });
                }
                // the skeleton = every transform of the import, as imported (the bind pose is the T-pose Unity wants)
                var skeleton = all.Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray();
                importer.humanDescription = new HumanDescription
                {
                    human = human.ToArray(), skeleton = skeleton,
                    upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                    armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
                };
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.clipAnimations = ClipSettings(importer, pm);
                importer.SaveAndReimport();
                model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            }
            else if (!SameClips(importer, pm))
            {
                // the file was replaced by a newer export with other clips (the same name keeps the old .meta's clip list)
                importer.clipAnimations = ClipSettings(importer, pm);
                importer.SaveAndReimport();
                model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            }
            var avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
            var clipNames = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).Select(c => c.name).ToArray();
            var line = $"[Poly Molly] {modelPath}: rig {pm.rig.convention}, avatar {(avatar == null ? "missing" : (avatar.isHuman ? "Humanoid" : "Generic") + (avatar.isValid ? " valid" : " INVALID"))}, " +
                       $"{importer.humanDescription.human?.Length ?? 0} human bones, clips [{string.Join(", ", clipNames)}]" + (missing.Count > 0 ? $", not found: {string.Join(", ", missing)}" : "");
            if (avatar == null || !avatar.isValid || !avatar.isHuman || missing.Count > 0) Debug.LogWarning(line); else Debug.Log(line);
            Log.Add(line);
            return line;
        }

        // ---------------------------------------------------------------- material
        static void SetTex(Material m, Texture t, params string[] props) { foreach (var p in props) if (m.HasProperty(p)) m.SetTexture(p, t); }
        static void SetCol(Material m, Color c, params string[] props) { foreach (var p in props) if (m.HasProperty(p)) m.SetColor(p, c); }
        static void SetF(Material m, float v, params string[] props) { foreach (var p in props) if (m.HasProperty(p)) m.SetFloat(p, v); }

        public static Material EnsureMaterial(string dir, PmFile pm)
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            var rpName = rp != null ? rp.GetType().Name : "";
            var shader = rpName.Contains("Universal") ? Shader.Find("Universal Render Pipeline/Lit")
                       : rpName.Contains("HDRenderPipeline") ? Shader.Find("HDRP/Lit")
                       : Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Standard");
            var path = MaterialPath(dir, pm.name);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != shader) mat.shader = shader;

            var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{pm.material.baseMap}");
            if (baseTex == null) Debug.LogWarning($"[Poly Molly] {pm.name}: palette texture {pm.material.baseMap} not found in {dir}");
            SetTex(mat, baseTex, "_BaseMap", "_MainTex", "_BaseColorMap");
            SetCol(mat, Color.white, "_BaseColor", "_Color");
            SetF(mat, Mathf.Clamp01(pm.material.metallic), "_Metallic");
            SetF(mat, 1f - Mathf.Clamp01(pm.material.roughness), "_Smoothness", "_Glossiness");
            SetF(mat, 0f, "_SmoothnessTextureChannel");
            SetF(mat, 1f, "_SpecularHighlights", "_EnvironmentReflections");

            var em = string.IsNullOrEmpty(pm.material.emissionMap) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{pm.material.emissionMap}");
            if (em != null && pm.material.emissionStrength > 0)
            {
                // emission = palette (sRGB → linear) × strength in linear space. Linear: Unity gamma-decodes colour
                // properties, so k^2.2 = s. Gamma: the shader adds emission in gamma space, where the same light is
                // palette × s^(1/2.2) — the raw s blew night lights out to white (lost hue in Built-in Gamma)
                float s = pm.material.emissionStrength;
                float k = Mathf.LinearToGammaSpace(s);
                // Gamma renders in LDR: above 1 the brightest lamp channel clips and the light turns white, so cap it
                if (QualitySettings.activeColorSpace == ColorSpace.Gamma) k = Mathf.Min(k, 0.5f);
                SetTex(mat, em, "_EmissionMap", "_EmissiveColorMap");
                SetCol(mat, new Color(k, k, k, 1f), "_EmissionColor", "_EmissiveColor");
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                SetCol(mat, Color.black, "_EmissionColor");
                mat.DisableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        /// <summary>see-through glass (pm.json glassMaterial): a copy of the palette material, transparent (alpha blended,
        /// no depth write, queue 3000) at the pane's alpha — URP Lit, HDRP Lit or Standard. Null when the pack has none.</summary>
        public static Material EnsureGlassMaterial(string dir, PmFile pm, Material palette)
        {
            if (pm.glassMaterial == null || string.IsNullOrEmpty(pm.glassMaterial.name) || palette == null) return null;
            var path = GlassMaterialPath(dir, pm.name);
            var g = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (g == null) { g = new Material(palette); AssetDatabase.CreateAsset(g, path); }
            else { g.shader = palette.shader; g.CopyPropertiesFromMaterial(palette); }
            float a = Mathf.Clamp01(pm.glassMaterial.alpha > 0 ? pm.glassMaterial.alpha : 0.4f);
            SetCol(g, new Color(1f, 1f, 1f, a), "_BaseColor", "_Color");
            var sn = g.shader != null ? g.shader.name : "";
            if (sn.Contains("Universal"))
            {
                SetF(g, 1f, "_Surface"); SetF(g, 0f, "_Blend"); SetF(g, 0f, "_ZWrite"); SetF(g, 0f, "_AlphaClip");
                SetF(g, (float)UnityEngine.Rendering.BlendMode.SrcAlpha, "_SrcBlend"); SetF(g, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha, "_DstBlend");
                g.SetOverrideTag("RenderType", "Transparent");
                g.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); g.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            else if (sn.Contains("HDRP"))
            {
                SetF(g, 1f, "_SurfaceType"); SetF(g, 0f, "_BlendMode"); SetF(g, 0f, "_ZWrite"); SetF(g, 0f, "_TransparentZWrite");
                g.SetOverrideTag("RenderType", "Transparent");
                g.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); g.EnableKeyword("_BLENDMODE_ALPHA");
            }
            else
            {
                // Standard "Transparent" mode (the inspector's own settings for _Mode 3)
                SetF(g, 3f, "_Mode");
                SetF(g, (float)UnityEngine.Rendering.BlendMode.One, "_SrcBlend"); SetF(g, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha, "_DstBlend"); SetF(g, 0f, "_ZWrite");
                g.SetOverrideTag("RenderType", "Transparent");
                g.DisableKeyword("_ALPHATEST_ON"); g.DisableKeyword("_ALPHABLEND_ON"); g.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            g.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            g.name = $"{pm.name}_pm_glass";
            EditorUtility.SetDirty(g);
            AssetDatabase.SaveAssetIfDirty(g);
            return g;
        }

        // ---------------------------------------------------------------- prefab
        static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static string Safe(string s) => string.IsNullOrEmpty(s) ? "item" : s.Replace('/', '_').Replace('\\', '_');

        // ---------------------------------------------------------------- moving parts
        // PolyMollyPart lives in the runtime assembly (PolyMolly/Runtime/PolyMollyPart.cs, shipped only in packs with moving
        // parts), so it is found by name: this editor script compiles without it
        static Type partType;
        static Type PartType()
        {
            if (partType != null) return partType;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType("PolyMolly.PolyMollyPart"); if (t != null) return partType = t; }
            return null;
        }
        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }
        /// <summary>A moving part's transform: under its parent's (pm.json "parent", opset 3: a front wheel under its steering
        /// pivot) when it hangs under one, else anywhere by name. Warns when the chain is lost (a flattened file).</summary>
        static Transform FindPart(Transform root, PmPart p, string model)
        {
            if (!string.IsNullOrEmpty(p.parent))
            {
                var up = FindDeep(root, p.parent);
                var tr = up != null ? FindDeep(up, p.node) : null;
                if (tr != null && tr != up) return tr;
                Debug.LogWarning($"[Poly Molly] {model}: moving part {p.node} is not under {p.parent} (a flattened file?): it turns on its own");
            }
            return FindDeep(root, p.node);
        }
        /// <summary>A PolyMollyPart on each moving part's node: axis mirrored with the model (sx), a turn in degrees the other
        /// way round when mirrored (a wheel: the angle kept, the axis turned round, see below). Returns how many it set up.</summary>
        static int AddParts(GameObject inst, PmFile pm, float sx)
        {
            if (pm.parts == null || pm.parts.Length == 0) return 0;
            var type = PartType();
            if (type == null) { Debug.LogWarning($"[Poly Molly] {pm.name}: PolyMollyPart.cs not found (PolyMolly/Runtime) — the moving parts get no component"); return 0; }
            int n = 0;
            foreach (var p in pm.parts)
            {
                var tr = FindPart(inst.transform, p, pm.name);
                if (tr == null) { Debug.LogWarning($"[Poly Molly] {pm.name}: moving part {p.node} not found in the model"); continue; }
                float k = p.kind == "slide" ? 1f : Mathf.Rad2Deg * sx;
                float a = p.min * k, b = p.max * k;
                // a wheel's Spin(degrees) has no range to mirror: its axis is turned round instead (a mirror turns a rotation
                // about a the other way, R(Ma, -θ) = R(-Ma, θ)), so Spin(+x) rolls the same way as Godot's spin(+x) and three.js
                var ax = p.kind == "spin" ? new Vector3(p.axis.x, sx * p.axis.y, sx * p.axis.z) : new Vector3(sx * p.axis.x, p.axis.y, p.axis.z);
                var d = new PmPartData { kind = p.kind, axis = ax.normalized, min = Mathf.Min(a, b), max = Mathf.Max(a, b), open = p.open * k, radius = p.radius, part = p.part, param = p.param };
                var comp = tr.gameObject.GetComponent(type);
                if (comp == null) comp = tr.gameObject.AddComponent(type);
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(d), comp);
                n++;
            }
            return n;
        }

        /// <summary>Builds (or rebuilds) &lt;name&gt;.prefab for one sidecar. Returns the prefab path or null.</summary>
        public static string Build(string sidecar)
        {
            if (!Busy.Add(sidecar)) return null;
            try
            {
                var pm = Read(sidecar);
                if (pm == null || string.IsNullOrEmpty(pm.model)) return null;
                var dir = Dir(sidecar);
                var modelPath = $"{dir}/{pm.model}";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (model == null)
                {
                    if (pm.format == "glb") Debug.LogWarning($"[Poly Molly] {pm.model}: no GLB importer — install glTFast (Package Manager › Add package by name › com.unity.cloud.gltfast), or use the FBX pack.");
                    else Debug.LogWarning($"[Poly Molly] {modelPath} is not imported yet.");
                    return null;
                }
                var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;

                // material: FBX → our palette material (also remapped into the model); GLB → glTFast's own materials
                Material mat = null, glassMat = null;
                if (importer != null)
                {
                    mat = EnsureMaterial(dir, pm);
                    glassMat = EnsureGlassMaterial(dir, pm, mat);
                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), string.IsNullOrEmpty(pm.material.name) ? "pm_palette" : pm.material.name);
                    var map = importer.GetExternalObjectMap();
                    bool remap = false;
                    if (!map.TryGetValue(id, out var cur) || cur != mat) { importer.AddRemap(id, mat); remap = true; }
                    if (glassMat != null)
                    {
                        var gid = new AssetImporter.SourceAssetIdentifier(typeof(Material), pm.glassMaterial.name);
                        if (!map.TryGetValue(gid, out var gcur) || gcur != glassMat) { importer.AddRemap(gid, glassMat); remap = true; }
                    }
                    if (remap)
                    {
                        importer.SaveAndReimport();
                        model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                    }
                }

                if (importer != null && IsRigged(pm)) EnsureHumanoid(importer, modelPath, pm, ref model);

                // scale check (1 m = 1 unit): corrects a wrong unit once, then only reports
                var probe = (GameObject)PrefabUtility.InstantiatePrefab(model);
                var size = RendererBounds(probe).size;
                UnityEngine.Object.DestroyImmediate(probe);
                float want = Mathf.Max(pm.size_m.x, pm.size_m.y, pm.size_m.z), got = Mathf.Max(size.x, size.y, size.z);
                float ratio = want > 0 ? got / want : 1f;
                if (importer != null && want > 0 && Mathf.Abs(ratio - 1f) > 0.02f && importer.userData != "polymolly:scale-fixed")
                {
                    importer.globalScale *= 1f / ratio;
                    importer.userData = "polymolly:scale-fixed";
                    importer.SaveAndReimport();
                    model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                    Debug.LogWarning($"[Poly Molly] {pm.model}: imported at {got:0.###} m instead of {want:0.###} m — globalScale set to {importer.globalScale:0.####}.");
                }

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                try
                {
                    inst.name = pm.name;
                    if (mat != null)
                        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                        {
                            // one palette material per sub-mesh; a see-through pane's sub-mesh (pm_glass) keeps the glass material
                            var subs = r.sharedMaterials;
                            r.sharedMaterials = Enumerable.Range(0, Mathf.Max(1, subs.Length)).Select(k =>
                                glassMat != null && k < subs.Length && subs[k] != null && (subs[k] == glassMat || subs[k].name.Contains("pm_glass")) ? glassMat : mat).ToArray();
                        }

                    // handedness: Unity mirrors glTF/FBX X. Confirm with the bounds when the model is asymmetric.
                    var b = RendererBounds(inst);
                    float tol = Mathf.Max(0.01f, want * 0.01f);
                    bool mirrored = Mathf.Abs(b.min.x + pm.bounds_max.x) < tol && Mathf.Abs(b.max.x + pm.bounds_min.x) < tol;
                    bool plain = Mathf.Abs(b.min.x - pm.bounds_min.x) < tol && Mathf.Abs(b.max.x - pm.bounds_max.x) < tol;
                    float sx = plain && !mirrored ? 1f : -1f;
                    Vector3 P(Vector3 v) => new Vector3(sx * v.x, v.y, v.z);
                    Quaternion Q(Quaternion q) => sx < 0 ? new Quaternion(q.x, -q.y, -q.z, q.w) : q;

                    foreach (var c in pm.colliders ?? new PmCollider[0])
                    {
                        var go = new GameObject("col_" + Safe(c.name));
                        go.transform.SetParent(inst.transform, false);
                        go.transform.localPosition = P(c.center);
                        var q = c.rotation; if (q.x == 0 && q.y == 0 && q.z == 0 && q.w == 0) q = Quaternion.identity;
                        go.transform.localRotation = Q(q);
                        if (c.type == "capsule")
                        {
                            var cc = go.AddComponent<CapsuleCollider>();
                            cc.radius = c.radius; cc.height = Mathf.Max(c.height, 2f * c.radius);
                            cc.direction = c.axis == "x" ? 0 : c.axis == "z" ? 2 : 1;
                        }
                        else go.AddComponent<BoxCollider>().size = c.size;
                    }
                    foreach (var s in pm.sockets ?? new PmSocket[0])
                    {
                        var go = new GameObject("socket_" + Safe(s.name));
                        go.transform.SetParent(inst.transform, false);
                        go.transform.localPosition = P(s.position);
                    }
                    int movers = AddParts(inst, pm, sx);
                    var prefabPath = $"{dir}/{pm.name}.prefab";
                    PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
                    var line = $"[Poly Molly] {prefabPath}: {b.size.x:0.###} × {b.size.y:0.###} × {b.size.z:0.###} m (expected {pm.size_m.x:0.###} × {pm.size_m.y:0.###} × {pm.size_m.z:0.###}), {(pm.colliders ?? new PmCollider[0]).Length} collider(s), {(pm.sockets ?? new PmSocket[0]).Length} socket(s), {movers} moving part(s), x {(sx < 0 ? "mirrored" : "kept")}";
                    Log.Add(line);
                    Debug.Log(line);
                    return prefabPath;
                }
                finally { UnityEngine.Object.DestroyImmediate(inst); }
            }
            finally { Busy.Remove(sidecar); }
        }
    }
}
#endif
