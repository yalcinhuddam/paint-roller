using UnityEngine;
using System.Collections;

namespace BoingKit
{
    public class BoingReactorFieldCPUSampler : MonoBehaviour
    {
        public BoingReactorField ReactorField;
        public float PositionSampleMultiplier, RotationSampleMultiplier;
        Vector3 impulse;
        float angle;
        bool bending;

        public void Bend(Vector3 center, float distance, float rotation)
        {
            if (!isActiveAndEnabled || transform.childCount == 0) return;
            Vector3 direction = Vector3.ProjectOnPlane(transform.position - center, Vector3.up).normalized;
            impulse = direction * (PositionSampleMultiplier * distance);
            angle = rotation * RotationSampleMultiplier;
            if (!bending) StartCoroutine(Spring());
        }

        IEnumerator Spring()
        {
            bending = true;
            var leaf = transform.GetChild(0);
            Vector3 origin = leaf.localPosition;
            Quaternion rest = leaf.localRotation;
            Vector3 offset = default;
            float tilt = 0;
            do
            {
                float blend = 1 - Mathf.Exp(-18 * Time.deltaTime);
                offset = Vector3.Lerp(offset, impulse, blend);
                tilt = Mathf.Lerp(tilt, angle, blend);
                leaf.localPosition = origin + transform.InverseTransformVector(offset);
                leaf.localRotation = Quaternion.AngleAxis(tilt, Vector3.Cross(Vector3.up,
                    transform.InverseTransformDirection(offset.normalized))) * rest;
                impulse = default;
                angle = 0;
                yield return null;
            } while (angle > 0 || tilt > .1f || offset.sqrMagnitude > .00001f);
            leaf.localPosition = origin;
            leaf.localRotation = rest;
            bending = false;
        }
    }
}
