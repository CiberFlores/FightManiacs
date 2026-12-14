using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Apoya en el suelo a un humanoide con apariencia propia. Las posturas se animaron para el X Bot y, al trasladarlas a cuerpos
    /// con otras proporciones, la cadera puede quedar unos centímetros alta o baja (pies flotando o hundidos). Después de animar,
    /// baja o sube el modelo lo justo para que el pie más bajo toque el suelo, solo cuando está cerca del suelo: en un salto o una
    /// patada voladora no corrige. Además, si la malla atraviesa el suelo (tumbado tras un KO: espalda y cadera de una apariencia más
    /// gruesa que el X Bot), sube el modelo lo justo con una muestra de puntos de la malla con piel. Solo presentación.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class FootGrounder : MonoBehaviour
    {
        /// <summary>Altura del suelo en coordenadas del padre (null: el propio padre está en el suelo).</summary>
        public Transform ground;
        /// <summary>Altura de reposo del hueso más bajo (dedos) sobre el suelo, medida en la pose de enlace.</summary>
        public float restHeight = 0.01f;
        /// <summary>Desplazamiento extra (entradas: llegar andando o caer desde el aire). Mientras haya altura no se apoya.</summary>
        public Vector3 extra;
        /// <summary>Evita que el cuerpo atraviese el suelo (solo sube el modelo; necesita la malla legible).</summary>
        public bool bodyContact = true;
        /// <summary>Puntos de la malla que se comprueban por fotograma.</summary>
        public const int MaxContactSamples = 160;

        SkinnedMeshRenderer _smr;
        Vector3[] _samplePos;
        BoneWeight[] _sampleWeights;
        Matrix4x4[] _bind;
        Matrix4x4[] _skin;
        Transform[] _bones;

        /// <summary>Puntos de contacto activos (0 si la malla no es legible).</summary>
        public int ContactSamples => _samplePos != null ? _samplePos.Length : 0;
        /// <summary>Lo que se subió el modelo en el último fotograma para que el cuerpo no atraviese el suelo (m).</summary>
        public float BodyLift { get; private set; }

        Animator _animator;
        readonly Transform[] _feet = new Transform[4];
        Vector3 _base;
        bool _ready;
        float _offset;

        public float Offset => _offset;

        void Start()
        {
            _animator = GetComponentInChildren<Animator>();
            if (_animator == null || !_animator.isHuman) { enabled = false; return; }
            _feet[0] = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            _feet[1] = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
            _feet[2] = _animator.GetBoneTransform(HumanBodyBones.LeftToes);
            _feet[3] = _animator.GetBoneTransform(HumanBodyBones.RightToes);
            _base = transform.localPosition;
            _ready = true;
            InitContactSamples();
        }

        // Muestra uniforme de vértices con sus pesos y las bindposes, para hacer el skinning de esos pocos puntos en CPU.
        void InitContactSamples()
        {
            _smr = GetComponentInChildren<SkinnedMeshRenderer>(true);
            var mesh = _smr != null ? _smr.sharedMesh : null;
            if (mesh == null || !mesh.isReadable || mesh.vertexCount == 0) return;
            var v = mesh.vertices; var w = mesh.boneWeights; if (w.Length != v.Length) return;
            int step = Mathf.Max(1, v.Length / MaxContactSamples);
            int n = (v.Length + step - 1) / step;
            _samplePos = new Vector3[n]; _sampleWeights = new BoneWeight[n];
            for (int i = 0, k = 0; i < v.Length && k < n; i += step, k++) { _samplePos[k] = v[i]; _sampleWeights[k] = w[i]; }
            _bind = mesh.bindposes; _bones = _smr.bones; _skin = new Matrix4x4[_bones.Length];
        }

        float LowestContactPoint()
        {
            for (int b = 0; b < _bones.Length; b++) _skin[b] = _bones[b] != null ? _bones[b].localToWorldMatrix * _bind[b] : Matrix4x4.identity;
            float low = float.MaxValue;
            for (int i = 0; i < _samplePos.Length; i++)
            {
                var w = _sampleWeights[i]; var p = _samplePos[i];
                float y = w.weight0 * _skin[w.boneIndex0].MultiplyPoint3x4(p).y + w.weight1 * _skin[w.boneIndex1].MultiplyPoint3x4(p).y
                        + w.weight2 * _skin[w.boneIndex2].MultiplyPoint3x4(p).y + w.weight3 * _skin[w.boneIndex3].MultiplyPoint3x4(p).y;
                if (y < low) low = y;
            }
            return low;
        }

        void LateUpdate()
        {
            if (!_ready) return;
            transform.localPosition = _base + extra;
            if (extra.y > 0.05f) { _offset = 0f; return; }
            float floor = ground != null ? ground.position.y : (transform.parent != null ? transform.parent.position.y : 0f);
            float low = float.MaxValue;
            foreach (var f in _feet) if (f != null) low = Mathf.Min(low, f.position.y);
            if (low == float.MaxValue) return;
            float h = low - floor - restHeight;
            // Cerca del suelo se corrige del todo; a partir de 8 cm se va soltando y desde 22 cm (salto) no se toca.
            float w = h <= 0f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.22f, h));
            float target = -h * w;
            _offset = Mathf.Lerp(_offset, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 30f));
            var up = transform.parent != null ? transform.parent.InverseTransformDirection(Vector3.up) : Vector3.up;
            float scale = transform.parent != null ? transform.parent.lossyScale.y : 1f;
            transform.localPosition = _base + extra + up * (_offset / Mathf.Max(0.0001f, scale));

            // Cuerpo tumbado: la espalda o la cadera no deben quedar bajo el suelo. Solo sube; de pie el punto más bajo es la suela.
            BodyLift = 0f;
            if (!bodyContact || _samplePos == null) return;
            float pen = floor - LowestContactPoint();
            if (pen <= 0.005f) return;
            BodyLift = pen;
            transform.localPosition += up * (pen / Mathf.Max(0.0001f, scale));
        }
    }
}
