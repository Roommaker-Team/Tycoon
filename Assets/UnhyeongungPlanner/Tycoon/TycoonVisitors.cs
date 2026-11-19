using System.Collections.Generic;
using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonVisitors
    {
        private sealed class Guest
        {
            public Transform Body;
            public Animator Animation;
            public int Waypoint;
            public int Direction = 1;
            public float Pause;
            public bool Leaving, Counted, Walking;
        }

        private const int MaxQueue = 8;
        private const float QueueSpacing = .85f;
        private const float TourSpeed = 3.35f;
        private static readonly int Walking = Animator.StringToHash("Walking");
        private readonly TycoonOperationConfig config;
        private readonly Transform parent;
        private readonly List<Guest> waiting = new List<Guest>();
        private readonly List<Guest> touring = new List<Guest>();
        private readonly List<Guest> dismissed = new List<Guest>();
        private int todayDemand, spawned;
        private float untilArrival;

        public int QueueCount => waiting.Count;
        public int InsideCount => touring.Count;
        public bool CanAdmit => waiting.Count != 0 &&
            (waiting[0].Body.position - config.QueueHead).sqrMagnitude < .06f;

        public TycoonVisitors(TycoonOperationConfig config, Transform parent)
        {
            this.config = config;
            this.parent = parent;
        }

        public void Open(int demand)
        {
            todayDemand = demand;
            spawned = 0;
            untilArrival = .75f;
        }

        public void Admit()
        {
            var guest = waiting[0];
            waiting.RemoveAt(0);
            touring.Add(guest);
        }

        public void Close()
        {
            dismissed.AddRange(waiting);
            waiting.Clear();
            foreach (var guest in touring)
            {
                if (guest.Leaving) continue;
                guest.Leaving = true;
                guest.Direction = -1;
                guest.Waypoint = Mathf.Min(guest.Waypoint, config.TourRoute.Length) - 1;
                guest.Pause = 0;
            }
        }

        public void Tick(float delta, bool open, System.Action onRestVisit)
        {
            if (open && spawned < todayDemand && waiting.Count < MaxQueue)
            {
                untilArrival -= delta;
                if (untilArrival <= 0f)
                {
                    var prefab = config.VisitorPrefabs[spawned % config.VisitorPrefabs.Length];
                    var objectRoot = Object.Instantiate(prefab, QueueSlot(MaxQueue + 1), Quaternion.identity, parent);
                    objectRoot.name = "관람객 " + (++spawned);
                    waiting.Add(new Guest
                    {
                        Body = objectRoot.transform, Animation = objectRoot.GetComponentInChildren<Animator>()
                    });
                    untilArrival = config.ArrivalInterval;
                }
            }

            for (int i = 0; i < waiting.Count; ++i)
                if (Move(waiting[i], QueueSlot(i), 2.1f, delta)) waiting[i].Body.rotation = Quaternion.Euler(0, 90, 0);
            for (int i = dismissed.Count - 1; i >= 0; --i)
                if (Move(dismissed[i], QueueSlot(MaxQueue + 1), 3f, delta)) Remove(dismissed, i);

            for (int i = touring.Count - 1; i >= 0; --i)
            {
                var guest = touring[i];
                if (guest.Pause > 0)
                {
                    guest.Pause -= delta;
                    continue;
                }
                if (guest.Waypoint < 0)
                {
                    if (Move(guest, QueueSlot(MaxQueue + 1), TourSpeed, delta)) Remove(touring, i);
                    continue;
                }
                if (guest.Waypoint == config.TourRoute.Length)
                {
                    guest.Direction = -1;
                    guest.Leaving = true;
                    guest.Waypoint -= 2;
                    continue;
                }
                if (!Move(guest, config.TourRoute[guest.Waypoint], TourSpeed, delta)) continue;
                if (!guest.Leaving && guest.Waypoint >= config.TourRoute.Length - 2)
                {
                    guest.Pause = guest.Waypoint == config.TourRoute.Length - 2 ? 2.5f : 4f;
                    guest.Body.rotation = Quaternion.Euler(0, 90, 0);
                    if (guest.Waypoint == config.TourRoute.Length - 1 && !guest.Counted)
                    {
                        guest.Counted = true;
                        onRestVisit();
                    }
                }
                guest.Waypoint += guest.Direction;
            }
        }

        private Vector3 QueueSlot(int index) => config.QueueHead + Vector3.left * (index * QueueSpacing);

        private static bool Move(Guest guest, Vector3 target, float speed, float delta)
        {
            target.y = guest.Body.position.y;
            var displacement = target - guest.Body.position;
            if (displacement.sqrMagnitude < .001f)
            {
                guest.Body.position = target;
                SetWalking(guest, false);
                return true;
            }
            var facing = new Vector3(displacement.x, 0f, displacement.z);
            if (facing.sqrMagnitude > .0001f) guest.Body.rotation = Quaternion.LookRotation(facing);
            var step = Vector3.MoveTowards(guest.Body.position, target, speed * delta);
            if (Physics.Raycast(new Vector3(step.x, 1.15f, step.z), Vector3.down, out var ground, 1.35f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                step.y = Mathf.MoveTowards(step.y, ground.point.y, delta * 3f);
            SetWalking(guest, true);
            guest.Body.position = step;
            return false;
        }

        private static void SetWalking(Guest guest, bool active)
        {
            if (guest.Animation == null || guest.Walking == active) return;
            guest.Walking = active;
            guest.Animation.SetBool(Walking, active);
        }

        private static void Remove(List<Guest> guests, int index)
        {
            Object.Destroy(guests[index].Body.gameObject);
            guests.RemoveAt(index);
        }
    }
}
