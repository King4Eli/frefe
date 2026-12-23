using UnityEngine;

namespace Frefe.City
{
    // Drives straight along one lane, obeys the lights, brakes for anything ahead, and wraps at the city edge.
    public class TrafficCar : MonoBehaviour
    {
        public CityGenerator city;
        public int axis;          // 0 = drives along X, 1 = along Z
        public int dir;           // +1 / -1
        public float lane;        // fixed coordinate on the other axis
        public float s;           // position along the driving axis
        public float cruise = 12f;
        public float halfLength = 2.2f;

        float speed;
        Vector3 Forward => axis == 0 ? new Vector3(dir, 0, 0) : new Vector3(0, 0, dir);

        void Start()
        {
            speed = cruise;
            Place();
        }

        void Update()
        {
            float target = cruise;
            float front = s + dir * halfLength;

            if (city.NextStopLine(axis, dir, front, out float stop))
            {
                float dist = (stop - front) * dir;
                var light = TrafficLights.State(axis);
                if (light == Signal.Red || (light == Signal.Yellow && dist > 6f))
                    target = Mathf.Min(target, Mathf.Max(0f, (dist - 0.5f) * 0.8f));
            }

            var fwd = Forward;
            var origin = transform.position + Vector3.up * 0.9f + fwd * (halfLength + 0.3f);
            if (Physics.BoxCast(origin, new Vector3(0.8f, 0.4f, 0.1f), fwd, out var hit, transform.rotation, 16f, ~0, QueryTriggerInteraction.Ignore))
                target = Mathf.Min(target, Mathf.Max(0f, (hit.distance - 2f) * 1.2f));

            speed = Mathf.MoveTowards(speed, target, (target < speed ? 10f : 3f) * Time.deltaTime);
            s += dir * speed * Time.deltaTime;
            if (s * dir > city.TrafficWrap) s = -dir * city.TrafficWrap;
            Place();
        }

        void Place()
        {
            transform.SetPositionAndRotation(
                axis == 0 ? new Vector3(s, 0.02f, lane) : new Vector3(lane, 0.02f, s),
                Quaternion.LookRotation(Forward));
        }
    }
}
