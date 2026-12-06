using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using TourAction = Unhyeongung.Tycoon.TycoonVisitorTours.Action;
using Pose = Unhyeongung.Tycoon.TycoonVisitorPose.Kind;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonVisitors
    {
        [Serializable]
        internal sealed class SavedState
        {
            public int demand, spawned, lastId, nextModel;
            public float untilArrival;
            public string previousModel;
            public string[] roster;
            public SavedGuest[] waiting, touring, dismissed;
            public SavedGroup[] groups;
        }

        [Serializable]
        internal sealed class SavedGuest
        {
            public string model;
            public int id, ordinal, waypoint, conduct, animationState;
            public Vector3 position, benchPosition;
            public Quaternion rotation;
            public float pause, conductTime, speed, animationSpeed, animationTime;
            public bool leaving, walking, waitingForPhoto, discarded, exitAfterPose, hasBench;
            public SavedStop[] route;
            public TycoonVisitorPose.SavedPose pose;
        }

        [Serializable]
        internal struct SavedStop
        {
            public Vector3 point, lookAt;
            public TourAction activity;
            public int exitShortcut;
        }

        [Serializable]
        internal sealed class SavedGroup
        {
            public int batch;
            public float remaining;
            public int[] members;
        }

        internal int GuestId(Transform guest)
        {
            if (guest == null) return -1;
            var found = waiting.Find(g => g.Body == guest) ?? touring.Find(g => g.Body == guest) ?? dismissed.Find(g => g.Body == guest);
            return found?.Id ?? -1;
        }

        internal Transform FindGuest(int id)
        {
            if (id <= 0) return null;
            var found = waiting.Find(g => g.Id == id) ?? touring.Find(g => g.Id == id) ?? dismissed.Find(g => g.Id == id);
            return found?.Body;
        }

        internal SavedState CaptureState() => new SavedState
        {
            demand = todayDemand, spawned = spawned, lastId = visitorId, untilArrival = untilArrival,
            nextModel = nextVisitorModel, previousModel = previousVisitorModel != null ? previousVisitorModel.name : "",
            roster = Array.ConvertAll(visitorRoster, model => model.name),
            waiting = waiting.ConvertAll(CaptureGuest).ToArray(), touring = touring.ConvertAll(CaptureGuest).ToArray(),
            dismissed = dismissed.ConvertAll(CaptureGuest).ToArray(),
            groups = photoGroups.ConvertAll(group => new SavedGroup
            {
                batch = group.Batch, remaining = group.TimeLeft, members = group.Guests.ConvertAll(g => g.Id).ToArray()
            }).ToArray()
        };

        private static SavedGuest CaptureGuest(Guest guest)
        {
            var animator = guest.Animation;
            var state = animator != null && animator.isInitialized && animator.layerCount > 0
                ? animator.GetCurrentAnimatorStateInfo(0) : default;
            return new SavedGuest
            {
                model = guest.Model.name, id = guest.Id, ordinal = guest.Ordinal, waypoint = guest.Waypoint,
                position = guest.Body.position, rotation = guest.Body.rotation, walking = guest.Walking,
                speed = guest.WalkSpeed, pause = guest.Pause, conduct = (int)guest.Conduct, conductTime = guest.ConductTime,
                leaving = guest.Leaving, waitingForPhoto = guest.WaitingForPhoto, discarded = guest.Discarded,
                exitAfterPose = guest.ExitAfterPose, animationState = state.fullPathHash, animationTime = state.normalizedTime,
                animationSpeed = animator != null ? animator.speed : 1f, hasBench = guest.Bench != null,
                benchPosition = guest.Bench != null ? guest.Bench.position : Vector3.zero,
                pose = guest.Pose != null ? guest.Pose.CaptureState() : default,
                route = guest.Route == null ? Array.Empty<SavedStop>() : guest.Route.ConvertAll(stop => new SavedStop
                {
                    point = stop.Point, lookAt = stop.LookAt, activity = stop.Activity, exitShortcut = stop.ExitShortcut
                }).ToArray()
            };
        }

        internal static bool IsValidSave(SavedState data)
        {
            if (data == null || data.demand < 0 || data.spawned < 0 || data.spawned > data.demand || data.lastId < data.spawned ||
                !TycoonSaveFile.Finite(data.untilArrival) || data.roster == null || data.nextModel < 0 || data.nextModel > data.roster.Length ||
                data.waiting == null || data.touring == null || data.dismissed == null || data.groups == null) return false;
            var models = new HashSet<string>();
            foreach (var name in data.roster)
                if (string.IsNullOrEmpty(name) || !models.Add(name)) return false;
            if (!string.IsNullOrEmpty(data.previousModel) && !models.Contains(data.previousModel)) return false;
            var ids = new HashSet<int>();
            var groupMembers = new Dictionary<int, int>();
            var drops = new HashSet<int>();
            foreach (var list in new[] { data.waiting, data.touring, data.dismissed })
            foreach (var guest in list)
            {
                if (!ValidGuest(guest, ReferenceEquals(list, data.touring)) || !models.Contains(guest.model) ||
                    guest.id > data.lastId || !ids.Add(guest.id)) return false;
                if (guest.waitingForPhoto) groupMembers.Add(guest.id, (guest.ordinal - 1) / 3);
                if (guest.pose.heldLitter > 0 && !drops.Add(guest.pose.heldLitter)) return false;
            }
            var batches = new HashSet<int>();
            foreach (var group in data.groups)
            {
                if (group == null || group.batch < 0 || !batches.Add(group.batch) || !TycoonSaveFile.Finite(group.remaining) ||
                    group.remaining < 0f || group.members == null || group.members.Length == 0 || group.members.Length > 3) return false;
                foreach (var id in group.members)
                {
                    if (!groupMembers.TryGetValue(id, out var batch) || group.batch != batch) return false;
                    groupMembers.Remove(id);
                }
            }
            return groupMembers.Count == 0;
        }

        private static bool ValidGuest(SavedGuest guest, bool touring)
        {
            if (guest == null || guest.id <= 0 || guest.ordinal <= 0 || !TycoonSaveFile.Finite(guest.position) ||
                !TycoonSaveFile.Finite(guest.rotation) || Quaternion.Dot(guest.rotation, guest.rotation) < .01f ||
                !TycoonSaveFile.Finite(guest.speed) || !TycoonSaveFile.Finite(guest.animationSpeed) ||
                !TycoonSaveFile.Finite(guest.animationTime) || !TycoonSaveFile.Finite(guest.conductTime) ||
                !TycoonSaveFile.Finite(guest.pause) || !Enum.IsDefined(typeof(Conduct), guest.conduct) ||
                guest.route == null || !Enum.IsDefined(typeof(Pose), guest.pose.activity) ||
                !TycoonSaveFile.Finite(guest.pose.duration) || !TycoonSaveFile.Finite(guest.pose.elapsed) ||
                !TycoonSaveFile.Finite(guest.pose.headRotation) || !TycoonSaveFile.Finite(guest.pose.lookAt) ||
                guest.pose.heldLitter < 0 || (guest.pose.heldLitter != 0 && guest.pose.activity != Pose.Discard)) return false;

            if (!touring)
                return guest.route.Length == 0 && !guest.waitingForPhoto && !guest.leaving && !guest.hasBench &&
                    guest.conduct == (int)Conduct.None && guest.pose.activity == Pose.None;
            if (guest.speed <= 0 || guest.route.Length == 0 || guest.waypoint < (guest.leaving ? -1 : 0) ||
                guest.waypoint > guest.route.Length || (guest.waypoint == guest.route.Length &&
                (guest.leaving || !guest.exitAfterPose || guest.pose.activity == Pose.None)) ||
                (guest.waitingForPhoto && (guest.waypoint < 1 || guest.leaving)) ||
                (guest.pose.activity == Pose.Sit && !guest.hasBench) || (guest.hasBench && !TycoonSaveFile.Finite(guest.benchPosition)) ||
                (guest.pose.activity != Pose.None && (guest.pose.duration <= 0 || guest.pose.elapsed < 0 || guest.pose.elapsed > guest.pose.duration)))
                return false;
            for (int i = 0; i < guest.route.Length; ++i)
            {
                var stop = guest.route[i];
                if (!TycoonSaveFile.Finite(stop.point) || !TycoonSaveFile.Finite(stop.lookAt) ||
                    !Enum.IsDefined(typeof(TourAction), stop.activity) || stop.exitShortcut < -1 || stop.exitShortcut >= i) return false;
            }
            return true;
        }

        internal void RestoreState(SavedState data)
        {
            if (!IsValidSave(data)) throw new InvalidOperationException("Invalid saved visitor state.");
            var models = new Dictionary<string, GameObject>();
            foreach (var prefab in config.VisitorPrefabs)
                if (prefab != null) models.Add(prefab.name, prefab);
            if (data.roster.Length != visitorRoster.Length || Array.Exists(data.roster, name => !models.ContainsKey(name)))
                throw new InvalidOperationException("The saved visitor models do not match this palace.");

            foreach (var list in new[] { waiting, touring, dismissed })
            {
                foreach (var guest in list)
                {
                    guest.Body.gameObject.SetActive(false);
                    Object.Destroy(guest.Body.gameObject);
                }
                list.Clear();
            }
            photoGroups.Clear();
            offenders.Clear();
            occupiedBenches.Clear();
            todayDemand = data.demand;
            spawned = data.spawned;
            visitorId = data.lastId;
            untilArrival = data.untilArrival;
            for (int i = 0; i < data.roster.Length; i++) visitorRoster[i] = models[data.roster[i]];
            previousVisitorModel = string.IsNullOrEmpty(data.previousModel) ? null : models[data.previousModel];
            nextVisitorModel = data.nextModel;

            foreach (var item in data.waiting) waiting.Add(RestoreGuest(item, models[item.model]));
            foreach (var item in data.touring) touring.Add(RestoreGuest(item, models[item.model]));
            foreach (var item in data.dismissed) dismissed.Add(RestoreGuest(item, models[item.model]));
            foreach (var item in data.groups)
            {
                var group = new PhotoGroup { Batch = item.batch, TimeLeft = item.remaining };
                foreach (int id in item.members) group.Guests.Add(touring.Find(guest => guest.Id == id));
                photoGroups.Add(group);
            }
        }

        private Guest RestoreGuest(SavedGuest item, GameObject model)
        {
            var actor = Object.Instantiate(model, item.position, item.rotation, parent);
            actor.name = "관람객 " + item.ordinal;
            var guest = new Guest
            {
                Model = model, Body = actor.transform, Animation = actor.GetComponentInChildren<Animator>(),
                Id = item.id, Ordinal = item.ordinal, Waypoint = item.waypoint, WalkSpeed = item.speed,
                Pause = item.pause, Conduct = (Conduct)item.conduct, ConductTime = item.conductTime,
                Leaving = item.leaving, WaitingForPhoto = item.waitingForPhoto, Discarded = item.discarded, ExitAfterPose = item.exitAfterPose
            };
            if (guest.Animation != null)
            {
                guest.Animation.speed = item.animationSpeed;
                SetWalking(guest, item.walking);
                if (item.animationState != 0 && guest.Animation.HasState(0, item.animationState))
                {
                    guest.Animation.Play(item.animationState, 0, item.animationTime);
                    guest.Animation.Update(0f);
                    guest.Body.SetPositionAndRotation(item.position, item.rotation);
                }
            }
            if (item.route.Length == 0) return guest;
            guest.Route = new List<TycoonVisitorTours.Stop>(item.route.Length);
            foreach (var stop in item.route)
                guest.Route.Add(new TycoonVisitorTours.Stop(stop.point, stop.activity, stop.lookAt, stop.exitShortcut));
            if (item.hasBench)
            {
                guest.Bench = tours.FindPlacedBench(item.benchPosition);
                if (guest.Bench == null || !occupiedBenches.Add(guest.Bench))
                    throw new InvalidOperationException("The bench reserved by a saved visitor could not be restored.");
            }
            guest.Pose = new TycoonVisitorPose(guest.Body, guest.Animation, phoneBody, phoneScreen, cameraLens);
            guest.Pose.RestoreState(item.pose, guest.Bench, cleaning);
            if (guest.Conduct == Conduct.Violating || guest.Conduct == Conduct.Warned || guest.Conduct == Conduct.Repeating)
            {
                MarkIncident(guest);
                if (guest.Conduct == Conduct.Repeating) guest.Marker.GetComponent<Renderer>().sharedMaterial = repeatMaterial;
            }
            return guest;
        }
    }
}
