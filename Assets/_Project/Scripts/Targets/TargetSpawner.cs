using System;
using System.Collections.Generic;
using UnityEngine;

namespace BallisticSimulator.Targets
{
    /// <summary>Configuración de la grilla de cajas target.</summary>
    [Serializable]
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
        public float Distance = 35f;    // metros desde el eje del cañón

        /// <summary>Total de cajas = Rows × Columns × Depth (0 si cualquiera es 0).</summary>
        public int TotalBoxes => Rows * Columns * Depth;

        /// <summary>Ancho de la pared, en metros.</summary>
        public float Width => Columns * BoxSize;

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
    /// Los cambios se ven: las cajas que ya estaban viajan a su nuevo lugar, las nuevas aparecen y las que
    /// sobran se achican. Soporta 0 cajas (modo sin targets para probar la trayectoria).
    /// </summary>
    public class TargetSpawner : MonoBehaviour
    {
        private const float SlideSeconds  = 0.45f;
        private const float AppearSeconds = 0.38f;
        private const float WaveSeconds   = 0.35f; // cuánto tarda en salir la última caja
        private const float LeaveSeconds  = 0.22f;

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
        private readonly Dictionary<Vector3Int, TargetBox> _cells = new Dictionary<Vector3Int, TargetBox>();
        private readonly Stack<TargetBox> _spare   = new Stack<TargetBox>();
        private readonly List<TargetBox>  _leaving = new List<TargetBox>();
        private readonly List<Vector3Int> _removed = new List<Vector3Int>();
        private bool _moving;

        public TargetGridConfig Config => _config;

        /// <summary>Se dispara cuando la pared vuelve a aparecer entera. Parámetro: masa de cada caja.</summary>
        public event Action<float> OnReappeared;

        /// <summary>Se dispara al cambiar la grilla, para acomodar el campo de tiro.</summary>
        public event Action<TargetGridConfig> OnConfigChanged;

        // La grilla inicial la pide la UI (SidePanelUI) al arrancar, para no armarla dos veces.

        // ── API pública ───────────────────────────────────────────────────────────

        /// <summary>
        /// Aplica una nueva configuración y lleva las cajas a su nuevo lugar.
        /// Devuelve true si hubo que recortarla para respetar el tope de cajas.
        /// </summary>
        public bool ApplyConfig(TargetGridConfig newConfig)
        {
            bool clamped = newConfig.ClampToLimit();
            _config = newConfig;
            Arrange();
            OnConfigChanged?.Invoke(_config);
            return clamped;
        }

        /// <summary>
        /// Hace aparecer la pared de nuevo, fila por fila. Muestra que cambió algo que no se nota
        /// a simple vista, como la masa, y rearma la pared después de un tiro.
        /// </summary>
        public void Reappear()
        {
            foreach (var (cell, box) in _cells)
                box.Appear(WaveDelay(cell), AppearSeconds);
            _moving = true;
            OnReappeared?.Invoke(_config.BoxMass);
        }

        /// <summary>Pone todas las cajas en su lugar sin animación, listas para disparar.</summary>
        public void PlaceAll()
        {
            foreach (TargetBox box in _cells.Values) box.Place();
            foreach (TargetBox box in _leaving) Release(box);
            _leaving.Clear();
            _moving = false;
        }

        /// <summary>Igual que <see cref="PlaceAll"/>, pero solo si quedó alguna caja en camino.</summary>
        public void FinishMoving()
        {
            if (_moving) PlaceAll();
        }

        /// <summary>Libera todas las cajas del estado congelado.</summary>
        public void UnfreezeAll()
        {
            foreach (TargetBox box in _cells.Values) box.Unfreeze();
        }

        /// <summary>Cantidad de cajas volcadas o fuera de su lugar.</summary>
        public int CountDown()
        {
            int count = 0;
            foreach (TargetBox box in _cells.Values)
                if (box.IsDown) count++;
            return count;
        }

        // ── Armado ────────────────────────────────────────────────────────────────

        private void Update()
        {
            if (!_moving) return;

            _moving = false;
            foreach (TargetBox box in _cells.Values) _moving |= box.Tick();

            for (int i = _leaving.Count - 1; i >= 0; i--)
            {
                if (_leaving[i].Tick()) { _moving = true; continue; }
                Release(_leaving[i]);
                _leaving.RemoveAt(i);
            }
        }

        private void Arrange()
        {
            if (_boxPrefab == null)
            {
                Debug.LogError("[TargetSpawner] No hay prefab de caja asignado.");
                return;
            }

            _removed.Clear();
            foreach (Vector3Int cell in _cells.Keys)
                if (cell.x >= _config.Depth || cell.y >= _config.Rows || cell.z >= _config.Columns) _removed.Add(cell);
            foreach (Vector3Int cell in _removed)
            {
                _cells[cell].Leave(LeaveSeconds);
                _leaving.Add(_cells[cell]);
                _cells.Remove(cell);
            }

            // Frente al arma, apoyada en el suelo y centrada a los lados. Se mide desde el eje del cañón y no
            // desde la boca, que se corre al cambiar el ángulo y arrastraba la pared.
            float   size = _config.BoxSize;
            Vector3 axis = _muzzleTransform.parent.position;
            var     origin = new Vector3(axis.x + _config.Distance, size * 0.5f, axis.z - (_config.Columns - 1) * size * 0.5f);

            for (int row = 0; row < _config.Rows; row++)
            for (int col = 0; col < _config.Columns; col++)
            for (int d = 0; d < _config.Depth; d++)
            {
                var  cell  = new Vector3Int(d, row, col);
                bool isNew = !_cells.TryGetValue(cell, out TargetBox box);
                if (isNew) _cells[cell] = box = TakeBox();

                if (_boxMaterials.Length > 0) box.SetMaterial(_boxMaterials[(row + col + d) % _boxMaterials.Length]);
                // Un cuarto de vuelta distinto en cada celda, para que no muestren todas la misma cara.
                int quarterTurns = (row * 7 + col * 3 + d * 5 + row * col) % 4;
                box.SetCell(origin + new Vector3(d, row, col) * size, Quaternion.Euler(0f, 90f * quarterTurns, 0f),
                    size, _config.BoxMass);

                if (isNew) box.Appear(WaveDelay(cell), AppearSeconds);
                else       box.Slide(SlideSeconds);
            }

            _moving = true;
        }

        private float WaveDelay(Vector3Int cell)
        {
            float rows = Mathf.Max(1, _config.Rows - 1), columns = Mathf.Max(1, _config.Columns - 1);
            return WaveSeconds * (0.75f * cell.y / rows + 0.25f * cell.z / columns);
        }

        private TargetBox TakeBox()
        {
            TargetBox box = _spare.Count > 0 ? _spare.Pop() : Instantiate(_boxPrefab, transform).GetComponent<TargetBox>();
            box.gameObject.tag = "Target";
            box.gameObject.SetActive(true);
            return box;
        }

        private void Release(TargetBox box)
        {
            box.gameObject.SetActive(false);
            _spare.Push(box);
        }
    }
}
