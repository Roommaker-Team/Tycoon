using System.Collections.Generic;
using UnityEngine;
using TourAction = Unhyeongung.Tycoon.TycoonVisitorTours.Action;
using Pose = Unhyeongung.Tycoon.TycoonVisitorPose.Kind;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonVisitors
    {
        private enum Conduct { None, Approaching, Violating, Warned, Repeating, Returning }

        private sealed class Guest
        {
            public Transform Body;
            public GameObject Model;
            public Animator Animation;
            public int Id, Ordinal, Waypoint;
            public float Pause, ConductTime, WalkSpeed;
            public bool Leaving, Walking, WaitingForPhoto, Discarded, ExitAfterPose;
            public List<TycoonVisitorTours.Stop> Route;
            public TycoonVisitorPose Pose;
            public Conduct Conduct;
            public Transform Marker, Bench;
            public Transform UpperArm, Forearm, Hand;
            public BoxCollider InteractionTarget;
        }

        private sealed class PhotoGroup
        {
            public int Batch;
            public float TimeLeft = 12f;
            public readonly List<Guest> Guests = new List<Guest>(3);
        }

        internal const float QueueSpacing = .85f;
        private const float TourSpeed = 3.35f;
        private static readonly int Walking = Animator.StringToHash("Walking");
        private readonly TycoonOperationConfig config;
        private readonly TycoonCleaning cleaning;
        private readonly TycoonVisitorTours tours;
        private readonly Material phoneBody, phoneScreen, cameraLens;
        private readonly List<PhotoGroup> photoGroups = new List<PhotoGroup>();
        private readonly GameObject[] visitorRoster;
        private GameObject previousVisitorModel;
        private int nextVisitorModel;
        private readonly Transform parent;
        private readonly Material warningMaterial, repeatMaterial, exhibitMaterial, ropeMaterial;
        private readonly List<Guest> waiting = new List<Guest>();
        private readonly List<Guest> touring = new List<Guest>();
        private readonly List<Guest> dismissed = new List<Guest>();
        private readonly Dictionary<Collider, Guest> offenders = new Dictionary<Collider, Guest>();
        private readonly HashSet<Transform> occupiedBenches = new HashSet<Transform>();
        private int todayDemand, spawned, visitorId;
        private float untilArrival;

        public int QueueCount => waiting.Count;
        public int InsideCount => touring.Count;
        public int IncidentCount => offenders.Count;
        public bool CanAdmit => waiting.Count != 0 &&
            (waiting[0].Body.position - config.QueueHead).sqrMagnitude < .06f;
        public Transform ReadyGuest => CanAdmit ? waiting[0].Body : null;

        public TycoonVisitors(TycoonOperationConfig config, TycoonCleaning cleaning, TycoonVisitorTours tours, Transform parent)
        {
            this.config = config;
            this.cleaning = cleaning;
            this.tours = tours;
            visitorRoster = System.Array.FindAll(config.VisitorPrefabs, prefab => prefab != null);
            nextVisitorModel = visitorRoster.Length;
            this.parent = parent;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            phoneBody = new Material(shader) { color = new Color(.095f, .12f, .14f) };
            phoneScreen = new Material(shader) { color = new Color(.23f, .49f, .58f) };
            cameraLens = new Material(shader) { color = new Color(.50f, .66f, .72f) };
            warningMaterial = new Material(shader) { color = new Color(1f, .55f, .055f) };
            repeatMaterial = new Material(shader) { color = new Color(.91f, .14f, .1f) };
            exhibitMaterial = new Material(shader) { color = new Color(.34f, .25f, .17f) };
            ropeMaterial = new Material(shader) { color = new Color(.60f, .16f, .08f) };

            var exhibit = config.TouchSpot + Vector3.right * .34f;
            TycoonFieldProps.AddPiece(parent, PrimitiveType.Cube, exhibitMaterial,
                exhibit + Vector3.up * .33f, new Vector3(.26f, .66f, .32f)).name = "노안당 관람 전시대";
            TycoonFieldProps.AddPiece(parent, PrimitiveType.Sphere, exhibitMaterial,
                exhibit + Vector3.up * .75f, new Vector3(.18f, .26f, .19f)).name = "노안당 관람 전시품";
            var boundary = config.RestrictedSpot + Vector3.forward * .35f;
            for (int i = -1; i <= 1; i += 2)
                TycoonFieldProps.AddPiece(parent, PrimitiveType.Cylinder, exhibitMaterial,
                    boundary + new Vector3(i * .25f, .27f, 0), new Vector3(.055f, .27f, .055f)).name = "출입 제한 표지 기둥";
            TycoonFieldProps.AddPiece(parent, PrimitiveType.Cube, ropeMaterial,
                boundary + Vector3.up * .51f, new Vector3(.5f, .035f, .035f)).name = "출입 제한 줄";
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
            guest.Route = tours.Plan(guest.Ordinal);
            guest.WalkSpeed = TourSpeed * Random.Range(.86f, 1.12f);
            guest.Pose = new TycoonVisitorPose(guest.Body, guest.Animation, phoneBody, phoneScreen, cameraLens);
            touring.Add(guest);
        }

        public void Close()
        {
            dismissed.AddRange(waiting);
            waiting.Clear();
            photoGroups.Clear();
            foreach (var guest in touring)
            {
                if (!guest.Leaving) BeginExit(guest);
                else guest.Pause = 0f;
            }
        }

        public void FinishDepartures()
        {
            for (int i = touring.Count - 1; i >= 0; --i) Remove(touring, i);
            for (int i = dismissed.Count - 1; i >= 0; --i) Remove(dismissed, i);
        }

        public void Tick(float delta, bool open)
        {
            if (open && visitorRoster.Length > 0 && spawned < todayDemand && waiting.Count < config.QueueCapacity)
            {
                untilArrival -= delta;
                if (untilArrival <= 0f)
                {
                    var model = NextVisitorModel();
                    var objectRoot = Object.Instantiate(model, QueueSlot(config.QueueCapacity + 1), Quaternion.identity, parent);
                    objectRoot.name = "관람객 " + (++spawned);
                    var animator = objectRoot.GetComponentInChildren<Animator>();
                    if (animator != null) animator.speed = Random.Range(.94f, 1.06f);
                    waiting.Add(new Guest
                    {
                        Body = objectRoot.transform, Model = model, Animation = animator,
                        Id = ++visitorId, Ordinal = spawned
                    });
                    untilArrival = config.ArrivalInterval;
                }
            }

            for (int i = 0; i < waiting.Count; ++i)
                if (Move(waiting[i], QueueSlot(i), 2.1f, delta)) waiting[i].Body.rotation = Quaternion.Euler(0, 90, 0);
            for (int i = dismissed.Count - 1; i >= 0; --i)
                if (Move(dismissed[i], QueueSlot(config.QueueCapacity + 1), 3f, delta)) Remove(dismissed, i);

            for (int i = touring.Count - 1; i >= 0; --i)
            {
                var guest = touring[i];
                if (guest.Conduct != Conduct.None)
                {
                    TickConduct(guest, delta);
                    continue;
                }
                if (guest.Pause > 0f)
                {
                    guest.Pause -= delta;
                    continue;
                }
                if (guest.Waypoint < 0)
                {
                    if (Move(guest, QueueSlot(config.QueueCapacity + 1), guest.WalkSpeed, delta)) Remove(touring, i);
                    continue;
                }
                if (guest.WaitingForPhoto) continue;
                if (guest.Pose.Activity != Pose.None)
                {
                    guest.Pose.Tick(delta);
                    if (guest.ExitAfterPose && guest.Pose.Activity == Pose.None) FinishRest(guest);
                    continue;
                }
                var stop = guest.Route[guest.Waypoint];
                if (!MoveAlongTour(guest, stop.Point, delta)) continue;
                if (guest.Leaving)
                {
                    if (stop.Activity == TourAction.EnterPorch || stop.Activity == TourAction.LeavePorch)
                        cleaning.OnExhibitExit(guest.Id);
                    guest.Waypoint = stop.ExitShortcut >= 0 ? stop.ExitShortcut : guest.Waypoint - 1;
                    continue;
                }
                ++guest.Waypoint;
                Visit(guest, stop);
            }
            TickPhotoGroups(delta);
        }

        private void Visit(Guest guest, TycoonVisitorTours.Stop stop)
        {
            switch (stop.Activity)
            {
                case TourAction.Photograph:
                    guest.Pose.Begin(Pose.Photograph, stop.LookAt, Random.Range(2.5f, 3.8f));
                    break;
                case TourAction.Selfie:
                    guest.Pose.Begin(Pose.Selfie, stop.LookAt, Random.Range(2.5f, 3.8f));
                    break;
                case TourAction.GroupPhoto:
                    WaitForPhoto(guest);
                    break;
                case TourAction.ReadSign:
                    guest.Pose.Begin(Pose.Read, stop.LookAt, Random.Range(3.5f, 5.3f));
                    break;
                case TourAction.EnterPorch:
                    cleaning.OnExhibitEntry(guest.Id);
                    guest.Body.rotation = Quaternion.Euler(0, 90, 0);
                    if (guest.Ordinal % 3 == 0) guest.Conduct = Conduct.Approaching;
                    break;
                case TourAction.Interior:
                    guest.Pause = Random.Range(3.1f, 5.2f);
                    break;
                case TourAction.LeavePorch:
                    cleaning.OnExhibitExit(guest.Id);
                    break;
                case TourAction.Discard:
                    TryDiscard(guest);
                    break;
                case TourAction.Rest:
                    guest.Bench = tours.AddBenchVisit(guest.Route, stop.Point, occupiedBenches);
                    if (guest.Bench != null)
                    {
                        occupiedBenches.Add(guest.Bench);
                        TryDiscard(guest);
                    }
                    else if (TryDiscard(guest)) guest.ExitAfterPose = true;
                    else FinishRest(guest);
                    break;
                case TourAction.Sit:
                    guest.Pose.BeginSit(guest.Bench);
                    guest.ExitAfterPose = true;
                    break;
            }
        }

        private bool TryDiscard(Guest guest)
        {
            if (guest.Discarded || !guest.Pose.CanDiscard || !cleaning.TryDiscard(guest.Body, out var litter)) return false;
            guest.Discarded = true;
            if (litter == null) return false;
            guest.Pose.BeginDiscard(cleaning, litter);
            return true;
        }

        private void FinishRest(Guest guest)
        {
            BeginExit(guest);
            guest.Pause = Random.Range(2.3f, 4.2f);
        }

        private void WaitForPhoto(Guest guest)
        {
            int batch = (guest.Ordinal - 1) / 3;
            var group = photoGroups.Find(candidate => candidate.Batch == batch);
            if (group == null)
            {
                group = new PhotoGroup { Batch = batch };
                photoGroups.Add(group);
            }
            guest.WaitingForPhoto = true;
            group.Guests.Add(guest);
        }

        private void TickPhotoGroups(float delta)
        {
            for (int i = photoGroups.Count - 1; i >= 0; --i)
            {
                var group = photoGroups[i];
                group.TimeLeft -= delta;
                if (group.TimeLeft > 0f && group.Guests.Count < 3) continue;
                var photographer = group.Guests[0];
                var subject = Vector3.zero;
                for (int member = 1; member < group.Guests.Count; ++member)
                    subject += group.Guests[member].Body.position;
                photographer.WaitingForPhoto = false;
                if (group.Guests.Count == 1)
                {
                    photographer.Pose.Begin(Pose.Selfie, photographer.Route[photographer.Waypoint - 1].LookAt, 3.7f);
                }
                else
                {
                    subject /= group.Guests.Count - 1;
                    photographer.Pose.Begin(Pose.GroupPhotographer, subject + Vector3.up * 1.45f, 3.7f);
                    for (int member = 1; member < group.Guests.Count; ++member)
                    {
                        var guest = group.Guests[member];
                        guest.WaitingForPhoto = false;
                        guest.Pose.Begin(Pose.GroupMember, photographer.Body.position, 3.7f);
                    }
                }
                photoGroups.RemoveAt(i);
            }
        }

        public bool TryInteract(Collider hit, bool use, out string label)
        {
            label = null;
            if (!offenders.TryGetValue(hit, out var guest)) return false;
            string issue = IsRestricted(guest) ? "출입 제한 구역 진입" : "전시품 접촉";
            switch (guest.Conduct)
            {
                case Conduct.Violating:
                    label = $"E  관람 안내 · {issue}";
                    if (use)
                    {
                        guest.Conduct = Conduct.Warned;
                        guest.ConductTime = 3f;
                        label = "관람 안내 완료 · 행동을 지켜보세요.";
                    }
                    return true;
                case Conduct.Repeating:
                    label = $"E  정문 밖으로 퇴장 조치 · {issue} 반복";
                    if (use)
                    {
                        BeginExit(guest);
                        label = "관람객이 정문으로 이동합니다.";
                    }
                    return true;
                default:
                    label = "관람 안내 완료 · 행동 확인 중";
                    return true;
            }
        }

        public void Dispose()
        {
            Object.Destroy(phoneBody);
            Object.Destroy(phoneScreen);
            Object.Destroy(cameraLens);
            Object.Destroy(warningMaterial);
            Object.Destroy(repeatMaterial);
            Object.Destroy(exhibitMaterial);
            Object.Destroy(ropeMaterial);
        }

        public void ApplyPoses()
        {
            foreach (var guest in touring)
                guest.Pose.Apply();
            foreach (var guest in offenders.Values)
            {
                if (guest.Hand == null || guest.Conduct != Conduct.Violating) continue;
                var contact = config.TouchSpot + new Vector3(.25f, .82f, 0f);
                var elbow = Vector3.Lerp(guest.UpperArm.position, contact, .55f) + Vector3.down * .08f;
                AimBone(guest.UpperArm, guest.Forearm.position, elbow);
                AimBone(guest.Forearm, guest.Hand.position, contact);
            }
        }

        private static void AimBone(Transform bone, Vector3 currentEnd, Vector3 desiredEnd)
        {
            bone.rotation = Quaternion.FromToRotation(currentEnd - bone.position, desiredEnd - bone.position) * bone.rotation;
        }

        private void TickConduct(Guest guest, float delta)
        {
            switch (guest.Conduct)
            {
                case Conduct.Approaching:
                    if (!Move(guest, IsRestricted(guest) ? config.RestrictedSpot : config.TouchSpot, 1.4f, delta)) return;
                    if (!IsRestricted(guest)) guest.Body.rotation = Quaternion.Euler(0, 90, 0);
                    guest.Conduct = Conduct.Violating;
                    guest.ConductTime = 65f;
                    MarkIncident(guest);
                    break;
                case Conduct.Returning:
                    if (Move(guest, config.TourRoute[config.ExhibitWaypoint], 1.4f, delta)) guest.Conduct = Conduct.None;
                    break;
                default:
                    guest.ConductTime -= delta;
                    if (guest.ConductTime > 0f) return;
                    if (guest.Conduct == Conduct.Warned && IsRestricted(guest))
                    {
                        guest.Conduct = Conduct.Repeating;
                        guest.ConductTime = 65f;
                        guest.Marker.GetComponent<Renderer>().sharedMaterial = repeatMaterial;
                        return;
                    }
                    ClearIncident(guest);
                    guest.Conduct = Conduct.Returning;
                    break;
            }
        }

        private static bool IsRestricted(Guest guest) => guest.Ordinal % 2 != 0;

        private void MarkIncident(Guest guest)
        {
            guest.Marker = TycoonFieldProps.AddPiece(guest.Body, PrimitiveType.Cube, warningMaterial,
                Vector3.up * 1.98f, new Vector3(.15f, .15f, .08f));
            guest.Marker.localRotation = Quaternion.Euler(0, 0, 45f);
            guest.Marker.name = "관람 안내 필요";
            var target = guest.Body.gameObject.AddComponent<BoxCollider>();
            target.isTrigger = true;
            target.center = Vector3.up * 1.04f;
            target.size = new Vector3(.54f, 2.1f, .54f);
            guest.InteractionTarget = target;
            offenders.Add(target, guest);
            if (IsRestricted(guest)) return;
            foreach (var bone in guest.Body.GetComponentsInChildren<Transform>())
            {
                if (bone.name == "Bip01 R UpperArm") guest.UpperArm = bone;
                else if (bone.name == "Bip01 R Forearm") guest.Forearm = bone;
                else if (bone.name == "Bip01 R Hand") guest.Hand = bone;
            }
            if (guest.UpperArm == null || guest.Forearm == null) guest.Hand = null;
        }

        private void ClearIncident(Guest guest)
        {
            if (guest.InteractionTarget == null) return;
            offenders.Remove(guest.InteractionTarget);
            guest.InteractionTarget.enabled = false;
            guest.Marker.gameObject.SetActive(false);
            Object.Destroy(guest.InteractionTarget);
            Object.Destroy(guest.Marker.gameObject);
        }

        private void BeginExit(Guest guest)
        {
            if (guest.Bench != null)
            {
                occupiedBenches.Remove(guest.Bench);
                guest.Bench = null;
            }
            ClearIncident(guest);
            guest.Conduct = Conduct.None;
            guest.Leaving = true;
            guest.WaitingForPhoto = false;
            guest.ExitAfterPose = false;
            guest.Pose.End();
            guest.Waypoint--;
            guest.Pause = 0f;
        }

        private GameObject NextVisitorModel()
        {
            if (nextVisitorModel == visitorRoster.Length)
            {
                for (int i = visitorRoster.Length - 1; i > 0; --i)
                {
                    int other = Random.Range(0, i + 1);
                    (visitorRoster[i], visitorRoster[other]) = (visitorRoster[other], visitorRoster[i]);
                }
                if (visitorRoster.Length > 1 && visitorRoster[0] == previousVisitorModel)
                {
                    int other = Random.Range(1, visitorRoster.Length);
                    (visitorRoster[0], visitorRoster[other]) = (visitorRoster[other], visitorRoster[0]);
                }
                nextVisitorModel = 0;
            }
            previousVisitorModel = visitorRoster[nextVisitorModel++];
            return previousVisitorModel;
        }

        private Vector3 QueueSlot(int index) => config.QueueHead + Vector3.left * (index * QueueSpacing);

        private bool MoveAlongTour(Guest guest, Vector3 target, float delta)
        {
            bool through = guest.Route[guest.Waypoint].Activity == TourAction.Walk;
            Vector3 direction = target - guest.Body.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < .001f) return Move(guest, target, guest.WalkSpeed, delta, through);
            direction.Normalize();
            const float spacing = .57f;
            float travel = guest.WalkSpeed * delta;
            foreach (var other in touring)
            {
                if (other == guest || other.Leaving != guest.Leaving || !other.Walking || other.Waypoint < 0 ||
                    Vector3.Dot(other.Body.forward, direction) < .55f) continue;
                var offset = other.Body.position - guest.Body.position;
                if (Mathf.Abs(offset.y) > .35f) continue;
                offset.y = 0f;
                float forward = Vector3.Dot(offset, direction);
                if (forward <= .04f || forward >= spacing + travel ||
                    (offset - direction * forward).sqrMagnitude > .11f) continue;
                travel = Mathf.Max(0f, forward - spacing);
            }
            if (travel > .001f) return Move(guest, target, guest.WalkSpeed, travel / guest.WalkSpeed, through);
            SetWalking(guest, false);
            return false;
        }

        private static bool Move(Guest guest, Vector3 target, float speed, float delta, bool through = false)
        {
            Vector3 current = guest.Body.position;
            target.y = current.y;
            var displacement = target - current;
            bool arrived = displacement.sqrMagnitude < .001f;
            if (!arrived) guest.Body.rotation = Quaternion.LookRotation(displacement);
            var step = arrived ? target : Vector3.MoveTowards(current, target, speed * delta);
            if (through) arrived = (step - target).sqrMagnitude < .001f;
            if (Physics.Raycast(new Vector3(step.x, 1.15f, step.z), Vector3.down, out var ground, 1.35f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                step.y = Mathf.MoveTowards(step.y, ground.point.y, delta * 3f);
            SetWalking(guest, through || !arrived);
            guest.Body.position = step;
            return arrived;
        }

        private static void SetWalking(Guest guest, bool active)
        {
            if (guest.Animation == null || guest.Walking == active) return;
            guest.Walking = active;
            guest.Animation.SetBool(Walking, active);
        }

        private void Remove(List<Guest> guests, int index)
        {
            var guest = guests[index];
            cleaning.OnExhibitExit(guest.Id);
            Object.Destroy(guest.Body.gameObject);
            guests.RemoveAt(index);
        }
    }
}
