using System.Collections.Generic;
using UnityEngine;

namespace BallisticSimulator.Targets
{
    /// <summary>Configuración de la grilla de cajas target.</summary>
    [System.Serializable]
    public class TargetGridConfig
    {
        /// <summary>
        /// Tope de cajas. En web la física corre en un solo hilo, así que el límite es menor.
        /// </summary>
        public const int MaxBoxes =
#if UNITY_WEBGL
            500;
#else
            1500;
#endif

        public int   Rows     = 5;
        public int   Columns  = 5;
        public int   Depth    = 2;      // capas en profundidad (eje X)
        public float BoxSize  = 0.4f;   // metros (lado del cubo)
        public float BoxMass  = 1.5f;   // kg
        public float Distance = 35f;    // metros desde la boca del arma

        /// <summary>Total de cajas = Rows × Columns × Depth (0 si cualquiera es 0).</summary>
        public int TotalBoxes => Rows * Columns * Depth;

        /// <summary>
        /// Ajusta la grilla para no superar <see cref="MaxBoxes"/>. Recorta primero la profundidad,
        /// que es lo que menos cambia la silueta. Devuelve true si tuvo que recortar.
        /// </summary>
        public bool ClampToLimit(int maxBoxes = MaxBoxes)
        {
            Rows    = Mathf.Clamp(Rows, 0, maxBoxes);
            Columns = Mathf.Clamp(Columns, 0, maxBoxes);
            Depth   = Mathf.Clamp(Depth, 0, maxBoxes);

            int face = Rows * Columns;
            if (face == 0 || Depth == 0 || (long)face * Depth <= maxBoxes) return false;

            Depth = Mathf.Max(1, maxBoxes / face);
            if (face > maxBoxes) Rows = Mathf.Max(1, maxBoxes / Columns);
            return true;
        }
    }

    /// <summary>
    /// Arma y resetea la grilla de cajas. Reutiliza las cajas entre disparos en vez de destruirlas.
    /// Soporta 0 cajas (modo sin targets para probar la trayectoria).
    /// </summary>
    public class TargetSpawner : MonoBehaviour
    {
        // ── Inspector ─────────────────────────────────────────────────────────────
        [Header("Config inicial")]
        [SerializeField] private TargetGridConfig _config = new TargetGridConfig();

        [Header("Prefab")]
        [SerializeField] private GameObject _boxPrefab;
        [Tooltip("Colores de caja. Se alternan en diagonal.")]
        [SerializeField] private Material[] _boxMaterials;

        [Header("Referencia al arma (origen de disparo)")]
        [SerializeField] private Transform _muzzleTransform;

        // ── Estado ────────────────────────────────────────────────────────────────
        private readonly List<TargetBox> _pool = new List<TargetBox>();
        private int _activeCount;

        public TargetGridConfig Config => _config;

        // La grilla inicial la pide la UI (SidePanelUI) al arrancar, para no armarla dos veces.

        // ── API pública ───────────────────────────────────────────────────────────

        /// <summary>
        /// Aplica una nueva configuración y rearma la grilla.
        /// Devuelve true si hubo que recortarla para respetar el tope de cajas.
        /// </summary>
        public bool ApplyConfig(TargetGridConfig newConfig)
        {
            bool clamped = newConfig.ClampToLimit();
            _config = newConfig;
            ResetTargets();
            return clamped;
        }

        /// <summary>Vuelve a poner todas las cajas en su lugar.</summary>
        public void ResetTargets()
        {
            if (_boxPrefab == null)
            {
                Debug.LogError("[TargetSpawner] No hay prefab de caja asignado.");
                return;
            }

            float   size      = _config.BoxSize;
            float   gridWidth = (_config.Columns - 1) * size;
            Vector3 muzzlePos    = _muzzleTransform != null ? _muzzleTransform.position : Vector3.zero;

            // Frente al arma, a la distancia configurada, apoyada en el suelo y centrada a los lados.
            var basePos = new Vector3(muzzlePos.x + _config.Distance, size * 0.5f, muzzlePos.z - gridWidth * 0.5f);

            int index = 0;
            for (int row = 0; row < _config.Rows; row++)
            for (int col = 0; col < _config.Columns; col++)
            for (int d = 0; d < _config.Depth; d++)
            {
                TargetBox box = GetBox(index++);
                box.MassKg = _config.BoxMass;
                box.SizeM  = size;
                if (_boxMaterials.Length > 0) box.SetMaterial(_boxMaterials[(row + col + d) % _boxMaterials.Length]);
                // Un cuarto de vuelta distinto en cada celda, para que no muestren todas la misma cara.
                int quarterTurns = (row * 7 + col * 3 + d * 5 + row * col) % 4;
                box.Place(basePos + new Vector3(d * size, row * size, col * size), Quaternion.Euler(0f, 90f * quarterTurns, 0f));
            }

            for (int i = index; i < _activeCount; i++)
                _pool[i].gameObject.SetActive(false);

            _activeCount = index;
        }

        /// <summary>Libera todas las cajas del estado congelado.</summary>
        public void UnfreezeAll()
        {
            for (int i = 0; i < _activeCount; i++)
                _pool[i].Unfreeze();
        }

        private TargetBox GetBox(int index)
        {
            if (index < _pool.Count)
            {
                TargetBox pooled = _pool[index];
                if (!pooled.gameObject.activeSelf) pooled.gameObject.SetActive(true);
                return pooled;
            }

            GameObject go = Instantiate(_boxPrefab, transform);
            go.name = $"TargetBox_{index}";
            go.tag  = "Target";

            var box = go.GetComponent<TargetBox>();
            _pool.Add(box);
            return box;
        }
    }
}
