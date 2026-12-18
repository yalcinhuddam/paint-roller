using UnityEngine;

namespace BoingKit
{
    public class BoingEffector : MonoBehaviour
    {
        public float Radius, FullEffectRadiusRatio, MaxImpulseSpeed;
        public bool ContinuousMotion;
        public float MoveDistance, LinearImpulse, RotationAngle, AngularImpulse;
        public bool DrawAffectedReactorFieldGizmos;
    }
}
