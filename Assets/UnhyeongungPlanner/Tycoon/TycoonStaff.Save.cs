using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStaff
    {
        [Serializable]
        internal sealed class SavedEmployee
        {
            public Role Role;
            public Zone CleaningZone;
            public int Completed;
            public bool HasActor, Walking, Carrying;
            public Vector3 Position, Approach;
            public Quaternion Rotation = Quaternion.identity;
            public float TimeLeft, SearchIn;
            public TycoonCleaning.Job JobKind;
            public int JobIndex = -1, ParcelIndex = -1, TicketGuestId = -1;
        }

        [Serializable]
        internal sealed class SavedState
        {
            public SavedEmployee[] Team;
            public int TicketClerkIndex = -1;
        }

        internal SavedState CaptureState()
        {
            var saved = new SavedState { Team = new SavedEmployee[team.Count], TicketClerkIndex = ticketClerkIndex };
            for (int i = 0; i < team.Count; i++)
            {
                var employee = team[i];
                var entry = new SavedEmployee
                {
                    Role = employee.Role,
                    CleaningZone = employee.CleaningZone,
                    Completed = employee.Completed,
                    HasActor = employee.Body != null,
                    Approach = employee.Approach,
                    SearchIn = employee.SearchIn,
                    JobKind = employee.CleaningJob.Kind
                };
                if (entry.HasActor)
                {
                    entry.Position = employee.Body.position;
                    entry.Rotation = employee.Body.rotation;
                }
                // A player can finish a job after the staff tick in the same frame.
                if (employee.Role == Role.Cleaning && employee.CleaningJob.Target != null &&
                    cleaning.StaffJobAvailable(employee.CleaningJob))
                    entry.JobIndex = cleaning.StaffJobIndex(employee.CleaningJob);
                if (employee.Role == Role.Delivery && (employee.Carrying || delivery.ParcelsAvailable(employee.Parcel)))
                {
                    entry.ParcelIndex = delivery.ParcelIndex(employee.Parcel);
                    entry.Carrying = employee.Carrying && entry.ParcelIndex >= 0;
                }
                if (employee.Role == Role.Ticketing && employee.TicketGuest != null)
                    entry.TicketGuestId = visitors.GuestId(employee.TicketGuest);
                if (entry.JobIndex >= 0 || entry.TicketGuestId >= 0) entry.TimeLeft = employee.TimeLeft;
                entry.Walking = employee.Walking && (entry.JobIndex >= 0 || entry.ParcelIndex >= 0);
                saved.Team[i] = entry;
            }
            return saved;
        }

        internal static bool IsValidSave(SavedState state)
        {
            if (state?.Team == null || state.Team.Length > Capacity || state.TicketClerkIndex < -1 ||
                state.TicketClerkIndex >= state.Team.Length) return false;
            var parcels = new HashSet<int>();
            var jobs = new HashSet<(TycoonCleaning.Job, int)>();
            for (int i = 0; i < state.Team.Length; i++)
            {
                var e = state.Team[i];
                if (e == null || !Enum.IsDefined(typeof(Role), e.Role) || !Enum.IsDefined(typeof(Zone), e.CleaningZone) ||
                    !Enum.IsDefined(typeof(TycoonCleaning.Job), e.JobKind) || e.Completed < 0 ||
                    e.JobIndex < -1 || e.ParcelIndex < -1 || e.TicketGuestId < -1 ||
                    !float.IsFinite(e.Position.sqrMagnitude) || !float.IsFinite(e.Approach.sqrMagnitude) ||
                    !Mathf.Approximately(Quaternion.Dot(e.Rotation, e.Rotation), 1f) ||
                    !float.IsFinite(e.SearchIn) || !float.IsFinite(e.TimeLeft) || e.TimeLeft < 0f) return false;
                if (e.JobIndex >= 0 && (e.Role != Role.Cleaning || !jobs.Add((e.JobKind, e.JobIndex)))) return false;
                if (e.ParcelIndex >= 0 && (e.Role != Role.Delivery || !parcels.Add(e.ParcelIndex))) return false;
                if ((e.Carrying && e.ParcelIndex < 0) || (e.Walking && e.JobIndex < 0 && e.ParcelIndex < 0)) return false;
                if (e.TicketGuestId >= 0 && (e.Role != Role.Ticketing || i != state.TicketClerkIndex)) return false;
                if (e.JobIndex < 0 && e.TicketGuestId < 0 && e.TimeLeft != 0f) return false;
                if (e.TimeLeft > (e.Role == Role.Ticketing ? TicketSeconds : WorkSeconds)) return false;
            }
            return state.TicketClerkIndex < 0 || state.Team[state.TicketClerkIndex].Role == Role.Ticketing;
        }

        internal static bool IsValidSave(SavedState state, TycoonDelivery.SavedState shipping, bool onShift)
        {
            if (!IsValidSave(state) || !TycoonDelivery.IsValidSave(shipping)) return false;
            if ((state.TicketClerkIndex >= 0) != (onShift && Array.Exists(state.Team, e => e.Role == Role.Ticketing))) return false;
            foreach (var e in state.Team)
            {
                if (onShift ? !e.HasActor : (e.JobIndex >= 0 || e.ParcelIndex >= 0 || e.TicketGuestId >= 0)) return false;
                if (e.ParcelIndex >= 0 && (!shipping.Parked || e.ParcelIndex >= shipping.Orders.Length ||
                    !shipping.Orders[e.ParcelIndex].HasParcel || e.ParcelIndex == shipping.PlayerParcel)) return false;
            }
            return true;
        }

        internal void RestoreState(SavedState state, bool onShift)
        {
            if (!IsValidSave(state, delivery.CaptureState(), onShift) ||
                (Array.Exists(state.Team, e => e.HasActor) && staffModels.Length == 0))
                throw new ArgumentException("Invalid staff state.", nameof(state));
            // The visitor, delivery and cleaning registries already refer to the loaded world.
            foreach (var old in team) if (old.Body != null) Object.Destroy(old.Body.gameObject);
            team.Clear();
            claimed.Clear();
            ticketClerkIndex = state.TicketClerkIndex;
            foreach (var e in state.Team)
            {
                int index = team.Count;
                var employee = new Employee
                {
                    Role = e.Role, CleaningZone = e.CleaningZone, Completed = e.Completed,
                    Approach = e.Approach, SearchIn = e.SearchIn
                };
                team.Add(employee);
                if (!e.HasActor) continue;
                MakeActor(employee, index);
                employee.Body.SetPositionAndRotation(e.Position, e.Rotation);
                employee.Badge.text = $"직원 {index + 1} · {RoleName(e.Role)}";
                employee.Body.gameObject.SetActive(onShift);
                if (!onShift) continue;

                if (e.JobIndex >= 0)
                {
                    employee.CleaningJob = cleaning.FindStaffJobByIndex(e.JobKind, e.JobIndex);
                    if (employee.CleaningJob.Target == null)
                        throw new ArgumentException("Saved cleaning target could not be restored.", nameof(state));
                    claimed.Add(employee.CleaningJob.Target);
                    employee.TimeLeft = e.TimeLeft;
                    if (employee.TimeLeft > 0f)
                    {
                        ShowCleaningTool(employee);
                        cleaning.ShowStaffLeafWork(employee.CleaningJob, 1f - employee.TimeLeft / WorkSeconds);
                    }
                }
                if (e.ParcelIndex >= 0)
                {
                    employee.Parcel = delivery.ParcelAt(e.ParcelIndex);
                    claimed.Add(employee.Parcel);
                    if (e.Carrying)
                    {
                        if (!delivery.PickUpForStaff(employee.Parcel, employee.Grip))
                            throw new ArgumentException("Saved staff parcel could not be attached.", nameof(state));
                        employee.Carrying = true;
                    }
                }
                if (e.TicketGuestId >= 0)
                {
                    employee.TicketGuest = visitors.FindGuest(e.TicketGuestId);
                    if (employee.TicketGuest == null)
                        throw new ArgumentException("Saved ticket guest could not be restored.", nameof(state));
                    employee.TimeLeft = e.TimeLeft;
                }
                SetWalking(employee, e.Walking);
            }
            ApplyPoses();
        }
    }
}
