using UnityEngine;

namespace GlistPrison.Player
{
    public sealed class ComicalPrisoner : MonoBehaviour
    {
        [SerializeField] private Transform head;
        [SerializeField] private Transform leftArm;
        [SerializeField] private Transform rightArm;
        [SerializeField] private Transform leftLeg;
        [SerializeField] private Transform rightLeg;
        private Vector3 previousPosition;
        private float phase;
        private float pitch;
        private bool crouched;

        private void OnEnable() => previousPosition = transform.root.position;
        public void SetPose(float lookPitch, bool crouching) { pitch = lookPitch; crouched = crouching; }

        private void LateUpdate()
        {
            float speed = Vector3.Distance(transform.root.position, previousPosition) / Mathf.Max(Time.deltaTime, 0.001f);
            previousPosition = transform.root.position;
            float amount = Mathf.Clamp01(speed / 3.8f);
            phase += Time.deltaTime * Mathf.Min(speed, 6) * 3;
            transform.localPosition = Vector3.up * ((crouched ? -0.65f : 0) + Mathf.Abs(Mathf.Sin(phase)) * amount * 0.045f);
            transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(phase) * amount * 5);
            if (head != null) head.localRotation = Quaternion.Euler(pitch * 0.7f, 0, Mathf.Sin(phase * 0.5f) * amount * 5);
            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(Mathf.Sin(phase) * amount * 32, 0, 8);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(-Mathf.Sin(phase) * amount * 32, 0, -8);
            if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(-Mathf.Sin(phase) * amount * 28, 0, 0);
            if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(Mathf.Sin(phase) * amount * 28, 0, 0);
        }
    }
}
