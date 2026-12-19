using UnityEngine;

namespace Generation.Runtime
{
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class RoomCamera : MonoBehaviour
    {
        public Transform target;
        public float deadZoneRadius = 0.5f;
        public float smoothTime = 0.25f;
        public float maxLag = 4f;
        private float maxShakeAmplitude = 0.5f;

        [SerializeField]
        private float shakeFrequency = 25f;
        [System.NonSerialized]
        public RectInt? RoomBounds;
        public static float ShakeScale = 1f;

        private Camera cam;

        // Camera position without any shake.
        private Vector3 basePosition;
        private Vector3 followVelocity;

        // Each camera owns its own temporary shake state.
        private float shakeAmplitude;
        private float shakeDuration;
        private float shakeRemaining;
        private float noiseTime;

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ShakeScale = 1f;
        }
        private void OnEnable()
        {
            cam = GetComponent<Camera>();
            basePosition = transform.position;
            followVelocity = Vector3.zero;
            noiseTime = 0f;
            ClearShake();
        }
        private void OnDisable()
        {
            ClearShake();
            followVelocity = Vector3.zero;
            transform.position = basePosition;
        }
        public static void Shake(float amplitude, float duration)
        {
            if (amplitude <= 0f || duration <= 0f || ShakeScale <= 0f)
                return;

            // This lookup happens only when something requests a shake.
            var mainCamera = Camera.main;
            if (mainCamera == null)
                return;

            if (mainCamera.TryGetComponent<RoomCamera>(out var roomCamera)
                && roomCamera.isActiveAndEnabled)
            {
                roomCamera.StartShake(amplitude, duration);
            }
        }
        private void StartShake(float amplitude, float duration)
        {
            float currentStrength = shakeDuration > 0f
                ? shakeAmplitude
                    * Mathf.Clamp01(shakeRemaining / shakeDuration)
                : 0f;
            shakeAmplitude = Mathf.Clamp(
                Mathf.Max(amplitude, currentStrength),
                0f,
                Mathf.Max(0f, maxShakeAmplitude));
            shakeDuration = Mathf.Max(0.01f, duration);
            shakeRemaining = shakeDuration;
        }
        public void SnapTo(Vector3 worldPosition)
        {
            worldPosition.z = basePosition.z;
            basePosition = ClampToRoom(worldPosition);
            followVelocity = Vector3.zero;
            ClearShake();
            transform.position = basePosition;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            FollowTarget(deltaTime);
            Vector3 offset = CalculateShakeOffset(deltaTime);
            transform.position = basePosition + offset;
        }

        private void FollowTarget(float deltaTime)
        {
            if (target == null || deltaTime <= 0f)
                return;

            Vector3 targetPosition = target.position;
            targetPosition.z = basePosition.z;
            Vector3 delta = targetPosition - basePosition;
            float distance = delta.magnitude;
            Vector3 desired = basePosition;

            if (distance <= deadZoneRadius)
            {
                followVelocity = Vector3.zero;
            }
            else if (distance > maxLag)
            {
                desired = targetPosition - delta / distance * maxLag;
                followVelocity = Vector3.zero;
            }
            else
            {
                desired = Vector3.SmoothDamp(
                    basePosition,
                    targetPosition,
                    ref followVelocity,
                    smoothTime,
                    Mathf.Infinity,
                    deltaTime);
            }

            Vector3 clamped = ClampToRoom(desired);
            if (clamped.x != desired.x)
                followVelocity.x = 0f;

            if (clamped.y != desired.y)
                followVelocity.y = 0f;

            basePosition = clamped;
        }

        private Vector3 CalculateShakeOffset(float deltaTime)
        {
            if (ShakeScale <= 0f)
            {
                ClearShake();
                return Vector3.zero;
            }
            if (shakeRemaining <= 0f)
                return Vector3.zero;

            shakeRemaining = Mathf.Max(0f, shakeRemaining - deltaTime);

            if (shakeRemaining <= 0f)
            {
                ClearShake();
                return Vector3.zero;
            }
            noiseTime += deltaTime * shakeFrequency;

            float fade = Mathf.Clamp01(shakeRemaining / shakeDuration);
            float strength = shakeAmplitude * fade * Mathf.Clamp01(ShakeScale);

            Vector2 noise = new Vector2(
                Mathf.PerlinNoise(noiseTime, 12.345f) * 2f - 1f,
                Mathf.PerlinNoise(98.765f, noiseTime) * 2f - 1f);
            noise = Vector2.ClampMagnitude(noise, 1f);

            return new Vector3(noise.x, noise.y, 0f) * strength;
        }

        private void ClearShake()
        {
            shakeAmplitude = 0f;
            shakeDuration = 0f;
            shakeRemaining = 0f;
        }

        private Vector3 ClampToRoom(Vector3 position)
        {
            if (!RoomBounds.HasValue)
                return position;

            RectInt bounds = RoomBounds.Value;
            float halfHeight = cam.orthographicSize;
            float halfWidth = halfHeight * cam.aspect;

            position.x = ClampAxis(
                position.x, bounds.xMin, bounds.xMax, halfWidth);

            position.y = ClampAxis(
                position.y, bounds.yMin, bounds.yMax, halfHeight);

            return position;
        }

        private static float ClampAxis(
            float value, float min, float max, float halfExtent)
        {
            float lower = min + halfExtent;
            float upper = max - halfExtent;

            return lower > upper
                ? (min + max) * 0.5f
                : Mathf.Clamp(value, lower, upper);
        }
    }
}