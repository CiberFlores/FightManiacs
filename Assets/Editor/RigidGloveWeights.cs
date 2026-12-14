using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Guantes rígidos (2026-12-05). El modelo de Rocco trae los guantes de boxeo pesados a los quince huesos de dedos de cada
    /// mano; los clips Humanoid cierran los dedos y el guante se pliega sobre sí mismo (medido en Blender: hasta 132 mm de
    /// desplazamiento; ver Fight Maniacs_Blender/04_informes/rocco_guante). La corrección validada en Blender
    /// (corregir_guante.py → Rocco_Tripo_guante.blend) es pasar esos pesos al hueso de la mano. Aquí se aplica esa misma
    /// operación al importar, sobre el FBX original: así el Avatar Humanoid, la escala y los huesos quedan idénticos (reexportar
    /// el FBX desde Blender cambiaba la pose de reposo del Avatar). La geometría, las UV y los materiales no se tocan.
    /// <para>2026-12-12: el guante seguía deformado. Los clips doblan la muñeca izquierda unos 52° casi siempre (18° la derecha) y
    /// la articulación de la mano del autorig está dentro del guante, así que el guante, repartido entre mano y antebrazo, se
    /// doblaba sobre sí mismo (hasta 200 mm, guante_antebrazo.py). Un guante de boxeo va vendado y rígido con el antebrazo: los
    /// pesos de la mano y de los dedos pasan ahora al ANTEBRAZO de su lado. Tras cambiar esta clase, reimportar el FBX.</para>
    /// </summary>
    public sealed class RigidGloveWeights : AssetPostprocessor
    {
        /// <summary>Modelos cuyos guantes cubren los dedos.</summary>
        static readonly string[] Models = { "Assets/Art/Characters/Fighters/RoccoTripo/RoccoTripo.fbx" };
        static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        public override uint GetVersion() => 2;

        void OnPostprocessModel(GameObject root)
        {
            if (System.Array.IndexOf(Models, assetPath) < 0) return;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Apply(smr);
        }

        /// <summary>Pasa al antebrazo de su lado el peso de la mano y de cada hueso de dedo. Devuelve cuántos vértices cambió.</summary>
        public static int Apply(SkinnedMeshRenderer smr)
        {
            var mesh = smr.sharedMesh;
            var bones = smr.bones;
            if (mesh == null || bones == null) return 0;
            var remap = new int[bones.Length];
            bool any = false;
            for (int i = 0; i < bones.Length; i++)
            {
                remap[i] = i;
                string n = bones[i] != null ? bones[i].name : "";
                string side = n.StartsWith("Left_") ? "Left_" : n.StartsWith("Right_") ? "Right_" : null;
                if (side == null || !(IsFinger(n) || n == side + "Hand")) continue;
                int hand = System.Array.FindIndex(bones, b => b != null && b.name == side + "LowerArm");
                if (hand >= 0) { remap[i] = hand; any = true; }
            }
            if (!any) return 0;
            var weights = mesh.boneWeights;
            int changed = 0;
            var sum = new Dictionary<int, float>(4);
            for (int v = 0; v < weights.Length; v++)
            {
                var w = weights[v];
                sum.Clear();
                bool touched = false;
                Add(sum, remap, w.boneIndex0, w.weight0, ref touched);
                Add(sum, remap, w.boneIndex1, w.weight1, ref touched);
                Add(sum, remap, w.boneIndex2, w.weight2, ref touched);
                Add(sum, remap, w.boneIndex3, w.weight3, ref touched);
                if (!touched) continue;
                var list = new List<KeyValuePair<int, float>>(sum);
                list.Sort((a, b) => b.Value.CompareTo(a.Value));
                float total = 0f;
                foreach (var kv in list) total += kv.Value;
                if (total <= 0f) continue;
                var r = new BoneWeight();
                for (int k = 0; k < list.Count && k < 4; k++)
                {
                    float x = list[k].Value / total;
                    if (k == 0) { r.boneIndex0 = list[k].Key; r.weight0 = x; }
                    else if (k == 1) { r.boneIndex1 = list[k].Key; r.weight1 = x; }
                    else if (k == 2) { r.boneIndex2 = list[k].Key; r.weight2 = x; }
                    else { r.boneIndex3 = list[k].Key; r.weight3 = x; }
                }
                weights[v] = r;
                changed++;
            }
            mesh.boneWeights = weights;
            return changed;
        }

        static bool IsFinger(string name)
        {
            foreach (var f in Fingers) if (name.Contains(f)) return true;
            return false;
        }

        static void Add(Dictionary<int, float> sum, int[] remap, int bone, float weight, ref bool touched)
        {
            if (weight <= 0f) return;
            int to = remap[bone];
            if (to != bone) touched = true;
            sum.TryGetValue(to, out float cur);
            sum[to] = cur + weight;
        }
    }
}
