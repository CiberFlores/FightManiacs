using System.IO;
using System.Linq;
using System.Text;
using FightManiacs.Runtime;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Importa las apariencias riggeadas en Blender (<c>Assets/Art/Characters/Fighters/&lt;Nombre&gt;/</c>: FBX con esqueleto de Mixamo y
    /// texturas 2K) como humanoides: configura el FBX y las texturas, crea el material URP y un prefab por apariencia, y asigna la
    /// apariencia base de cada luchador. Aditivo: se puede repetir sin duplicar nada.
    /// </summary>
    public static class FighterSkinImporter
    {
        public const string Root = "Assets/Art/Characters/Fighters";

        /// <summary>Apariencia base de cada luchador (asset del roster → carpeta de la apariencia). Provisional hasta que el usuario confirme.</summary>
        static readonly (string fighter, string skin)[] BaseSkins =
        {
            // 2026-11-25: roster high poly (Master Rig de Fight Maniacs_Blender/Characters). Clave = asset del roster.
            ("Rocco", "RoccoHP"), ("Brutus", "BrutusHP"), ("Tavo", "TavoHP"), ("Leng", "MiaLipaniHP"), ("Nadia", "GonnHP"),
            ("Dagan", "DaganHP"), ("Mira", "FlavioHP"), ("Hana", "LingFongHP"), ("Kaito", "EclipseHP"),
        };

        /// <summary>Apariencias especiales: modelos sin luchador propio que se desbloquean en el modo Fantasma.
        /// Vacía desde 2026-11-25: «El Toro Enmascarado» se retiró con las apariencias antiguas y la lucha libre es El Eclipse.</summary>
        static readonly (string id, string skin, string name, string desc)[] Specials = new (string, string, string, string)[0];

        [MenuItem("Fight Maniacs/Import Fighter Skins")]
        public static void Menu() => Debug.Log(Run());

        public static string Run()
        {
            var log = new StringBuilder();
            foreach (var dir in AssetDatabase.GetSubFolders(Root))
            {
                string n = Path.GetFileName(dir);
                string fbx = dir + "/" + n + ".fbx";
                if (!File.Exists(fbx)) continue;
                ConfigureTexture(dir + "/" + n + "_Albedo.png", TextureImporterType.Default, true);
                ConfigureTexture(dir + "/" + n + "_Normal.png", TextureImporterType.NormalMap, false);
                ConfigureTexture(dir + "/" + n + "_MetallicSmoothness.png", TextureImporterType.Default, false);
                ConfigurePortrait(dir + "/" + n + "_Portrait.png");

                var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                // Legible: FootGrounder hace el skinning de unos pocos puntos para que el cuerpo tumbado no atraviese el suelo.
                mi.isReadable = true;
                // Normales suaves recalculadas: las de la malla vienen partidas en las costuras de textura y el aura (que infla
                // la malla por la normal) la abría en parches cuadrados.
                mi.importNormals = ModelImporterNormals.Calculate;
                mi.normalCalculationMode = ModelImporterNormalCalculationMode.AngleWeighted;
                mi.normalSmoothingAngle = 180f;
                mi.importTangents = ModelImporterTangents.CalculateMikk;
                mi.SaveAndReimport();
                // Mapeo humanoide explícito con los nombres de Mixamo: el automático a veces toma el pulgar por la mano.
                var hd = mi.humanDescription;
                hd.human = MixamoHumanBones();
                mi.humanDescription = hd;
                mi.SaveAndReimport();
                // La pose de reposo del rig automático no es T-pose: sin esto las animaciones salen desviadas (ver AvatarTPose).
                AvatarTPose.Apply(fbx);
                // Master Rig high poly: los puños vienen flexionados en reposo (ver AvatarTPose.ApplyHands).
                if (n.EndsWith("HP")) AvatarTPose.ApplyHands(fbx);
                var avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();

                var mat = BuildMaterial(dir, n);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.sharedMaterial = mat;
                    smr.updateWhenOffscreen = true;
                    smr.quality = SkinQuality.Bone4;
                }
                var anim = go.GetComponent<Animator>();
                if (anim != null) { anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
                // Huesos twist del Master Rig (FM_*Twist): el Humanoid no los mueve; los reparte FighterTwistBones.
                if (go.GetComponent<FightManiacs.Presentation.FighterTwistBones>() == null &&
                    go.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith(FightManiacs.Presentation.FighterTwistBones.Prefix) && t.name.EndsWith(FightManiacs.Presentation.FighterTwistBones.Suffix)))
                    go.AddComponent<FightManiacs.Presentation.FighterTwistBones>();
                var prefabPath = dir + "/" + n + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                Object.DestroyImmediate(go);
                log.Append(n).Append(": avatar ").Append(avatar != null && avatar.isValid && avatar.isHuman ? "humanoide OK" : "INVÁLIDO")
                   .Append(" · altura ").Append(Height(model).ToString("0.00")).Append(" m\n");
            }

            foreach (var (fighter, skin) in BaseSkins)
            {
                var def = AssetDatabase.LoadAssetAtPath<FighterDefinitionAsset>("Assets/Data/Roster/" + fighter + ".asset");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/" + skin + "/" + skin + ".prefab");
                if (def == null || prefab == null) { log.Append("sin asignar: ").Append(fighter).Append(" ← ").Append(skin).Append('\n'); continue; }
                def.model = prefab;
                var portrait = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/" + skin + "/" + skin + "_Portrait.png");
                if (portrait != null) { def.portrait = portrait; def.selectionPortrait = portrait; }
                EditorUtility.SetDirty(def);
                log.Append(fighter).Append(" ← ").Append(skin).Append('\n');
            }
            // Apariencias especiales (las puede vestir cualquier luchador): en Resources para el armario.
            const string libPath = "Assets/Resources/Skins/AppearanceLibrary.asset";
            if (!AssetDatabase.IsValidFolder("Assets/Resources/Skins")) AssetDatabase.CreateFolder("Assets/Resources", "Skins");
            var lib = AssetDatabase.LoadAssetAtPath<AppearanceLibraryAsset>(libPath);
            if (lib == null) { lib = ScriptableObject.CreateInstance<AppearanceLibraryAsset>(); AssetDatabase.CreateAsset(lib, libPath); }
            lib.entries.Clear();
            foreach (var (id, skin, name, desc) in Specials)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/" + skin + "/" + skin + ".prefab");
                if (prefab == null) continue;
                lib.entries.Add(new AppearanceLibraryAsset.Entry { id = id, displayName = name, description = desc, model = prefab,
                    portrait = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/" + skin + "/" + skin + "_Portrait.png") });
                log.Append("especial: ").Append(name).AppendLine();
            }
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static HumanBone[] MixamoHumanBones()
        {
            var map = new System.Collections.Generic.List<(string human, string bone)>
            {
                ("Hips", "Hips"), ("Spine", "Spine"), ("Chest", "Spine1"), ("UpperChest", "Spine2"), ("Neck", "Neck"), ("Head", "Head"),
            };
            foreach (var side in new[] { "Left", "Right" })
            {
                map.Add((side + "Shoulder", side + "Shoulder")); map.Add((side + "UpperArm", side + "Arm"));
                map.Add((side + "LowerArm", side + "ForeArm")); map.Add((side + "Hand", side + "Hand"));
                map.Add((side + "UpperLeg", side + "UpLeg")); map.Add((side + "LowerLeg", side + "Leg"));
                map.Add((side + "Foot", side + "Foot")); map.Add((side + "Toes", side + "ToeBase"));
                foreach (var (finger, mix) in new[] { ("Thumb", "Thumb"), ("Index", "Index"), ("Middle", "Middle"), ("Ring", "Ring"), ("Little", "Pinky") })
                {
                    map.Add((side + " " + finger + " Proximal", side + "Hand" + mix + "1"));
                    map.Add((side + " " + finger + " Intermediate", side + "Hand" + mix + "2"));
                    map.Add((side + " " + finger + " Distal", side + "Hand" + mix + "3"));
                }
            }
            var bones = new HumanBone[map.Count];
            for (int i = 0; i < map.Count; i++)
            {
                bones[i] = new HumanBone { humanName = map[i].human, boneName = "mixamorig:" + map[i].bone };
                bones[i].limit.useDefaultValues = true;
            }
            return bones;
        }

        static float Height(GameObject model)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any ? b.size.y : 0f;
        }

        static void ConfigurePortrait(string path)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.maxTextureSize = 512;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }

        static void ConfigureTexture(string path, TextureImporterType type, bool srgb)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            ti.textureType = type;
            ti.sRGBTexture = type == TextureImporterType.NormalMap ? false : srgb;
            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        static Material BuildMaterial(string dir, string n)
        {
            string path = dir + "/" + n + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = shader;
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + n + "_Albedo.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + n + "_Normal.png");
            var ms = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + n + "_MetallicSmoothness.png");
            mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", Color.white);
            if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP"); }
            if (ms != null) { mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            mat.SetFloat("_Smoothness", 0.85f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
