using BallisticSimulator.Targets;
using UnityEngine;

namespace BallisticSimulator.Environment
{
    /// <summary>
    /// Corre hacia afuera lo que está al costado del campo de tiro cuando este se ensancha, para que una
    /// pared grande no termine encima de la estación. Lo más lejano se corre menos, y así nada se encima.
    /// </summary>
    public class RangeDecor : MonoBehaviour
    {
        private const float FullShiftUntil = 9f;  // hasta esta distancia al eje se corre todo lo que se ensancha
        private const float NoShiftFrom    = 95f;

        [SerializeField] private RangeEnvironment _range;
        [SerializeField] private TargetSpawner    _targets;
        [SerializeField] private Transform        _cannon;
        [Tooltip("Sus hijos directos se corren.")]
        [SerializeField] private Transform[]      _groups;

        private Transform[] _items;
        private Vector3[]   _rest;
        private float[]     _shift;

        private void Awake()
        {
            var items = new System.Collections.Generic.List<Transform>();
            foreach (Transform group in _groups)
                foreach (Transform child in group) items.Add(child);

            _items = items.ToArray();
            _rest  = System.Array.ConvertAll(_items, item => item.position);
            _shift = new float[_items.Length];

            _targets.OnConfigChanged += FitLane;
        }

        private void OnDestroy() => _targets.OnConfigChanged -= FitLane;

        private void FitLane(TargetGridConfig wall) => _range.FitLane(wall.Width, wall.Distance, wall.BoxSize);

        private void LateUpdate()
        {
            float narrow = RangeEnvironment.LaneHalfWidth(0f);
            for (int i = 0; i < _items.Length; i++)
            {
                float side  = Mathf.Abs(_rest[i].z - _cannon.position.z);
                float extra = RangeEnvironment.LaneHalfWidth(_rest[i].x - _cannon.position.x) - narrow;
                float shift = extra * (1f - Mathf.InverseLerp(FullShiftUntil, NoShiftFrom, side));
                if (Mathf.Approximately(shift, _shift[i])) continue;

                _shift[i] = shift;
                _items[i].position = _rest[i] + Vector3.forward * (Mathf.Sign(_rest[i].z - _cannon.position.z) * shift);
            }
        }
    }
}
