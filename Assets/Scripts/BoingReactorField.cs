using UnityEngine;

namespace BoingKit
{
    // Local approximation of the field using the original effector positions and radii.
    public class BoingReactorField : MonoBehaviour
    {
        public BoingEffector[] Effectors;
        public bool EnablePositionEffect, EnableRotationEffect;
        readonly Collider[] nearby = new Collider[128];

        void LateUpdate()
        {
            foreach (var source in Effectors)
            {
                if (!source || !source.isActiveAndEnabled || source.Radius <= 0) continue;
                var center = source.transform.position;
                int n = Physics.OverlapSphereNonAlloc(center, source.Radius, nearby,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (!nearby[i].TryGetComponent(out BoingReactorFieldCPUSampler tile)) continue;
                    float distance = Vector3.Distance(center, nearby[i].ClosestPoint(center));
                    float weight = Mathf.InverseLerp(source.Radius, source.Radius * source.FullEffectRadiusRatio, distance);
                    tile.Bend(center, EnablePositionEffect ? source.MoveDistance * weight : 0,
                        EnableRotationEffect ? source.RotationAngle * weight : 0);
                }
            }
        }
    }
}
