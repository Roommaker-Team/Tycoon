using System;
using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonDelivery
    {
        [Serializable]
        internal sealed class SavedOrder
        {
            public string FurnitureId;
            public int ArrivalDay, Slot;
            public bool HasParcel;
        }

        [Serializable]
        internal sealed class SavedState
        {
            public SavedOrder[] Orders;
            public int PlayerParcel = -1;
            public bool TruckActive, Driving, Parked;
            public float UntilDispatch, OpenTailgate;
            public Vector3 TruckPosition;
            public Quaternion TruckRotation = Quaternion.identity;
        }

        internal SavedState CaptureState()
        {
            var state = new SavedState
            {
                Orders = orders.ConvertAll(order => new SavedOrder
                {
                    FurnitureId = order.Item.Furniture.Id,
                    ArrivalDay = order.ArrivalDay,
                    Slot = order.Slot,
                    HasParcel = order.Parcel != null
                }).ToArray(),
                PlayerParcel = orders.IndexOf(carried),
                TruckActive = truck != null && truck.gameObject.activeSelf,
                Driving = driving,
                Parked = parked,
                UntilDispatch = untilDispatch,
                OpenTailgate = openTailgate
            };
            if (state.TruckActive)
            {
                state.TruckPosition = truck.transform.position;
                state.TruckRotation = truck.transform.rotation;
            }
            return state;
        }

        internal static bool IsValidSave(SavedState state)
        {
            if (state?.Orders == null || state.Orders.Length > Capacity ||
                state.PlayerParcel < -1 || state.PlayerParcel >= state.Orders.Length ||
                !float.IsFinite(state.UntilDispatch) || !float.IsFinite(state.OpenTailgate) ||
                state.OpenTailgate < 0f || state.OpenTailgate > 1f ||
                !float.IsFinite(state.TruckPosition.sqrMagnitude) ||
                !Mathf.Approximately(Quaternion.Dot(state.TruckRotation, state.TruckRotation), 1f)) return false;
            if ((state.Driving && state.Parked) || (state.Driving && state.OpenTailgate != 0f) ||
                (state.Parked && state.OpenTailgate != 1f) ||
                (!state.TruckActive && (state.Driving || state.Parked || state.OpenTailgate != 0f))) return false;
            int usedSlots = 0;
            foreach (var order in state.Orders)
            {
                if (order == null || string.IsNullOrWhiteSpace(order.FurnitureId) || order.ArrivalDay < 1 ||
                    order.Slot < 0 || order.Slot >= Capacity) return false;
                if (!order.HasParcel) continue;
                int slot = 1 << order.Slot;
                if (!state.TruckActive || (usedSlots & slot) != 0) return false;
                usedSlots |= slot;
            }
            return state.PlayerParcel < 0 || (state.Parked && state.Orders[state.PlayerParcel].HasParcel);
        }

        internal static bool IsValidSave(SavedState state, TycoonOperationConfig config)
        {
            if (!IsValidSave(state) || config == null || config.Catalogue == null ||
                ((state.TruckActive || state.Orders.Length != 0) && config.DeliveryTruck == null)) return false;
            return Array.TrueForAll(state.Orders, order => Array.Exists(config.Catalogue,
                item => item?.Furniture != null && item.Furniture.Id == order.FurnitureId));
        }

        internal int ParcelIndex(Collider parcel) => parcel == null ? -1 : orders.FindIndex(order => order.Parcel == parcel);
        internal Collider ParcelAt(int index) => index < 0 || index >= orders.Count ? null : orders[index].Parcel;

        internal void RestoreState(SavedState state)
        {
            if (!IsValidSave(state, config)) throw new ArgumentException("Invalid delivery state.", nameof(state));
            StartNextDay();
            orders.Clear();
            untilDispatch = state.UntilDispatch;
            openTailgate = state.OpenTailgate;
            driving = state.Driving;
            parked = state.Parked;
            if (state.TruckActive)
            {
                truck.transform.SetPositionAndRotation(state.TruckPosition, state.TruckRotation);
                truck.gameObject.SetActive(true);
                truck.SetTailgate(openTailgate);
                receivingTarget.gameObject.SetActive(!driving);
            }
            foreach (var saved in state.Orders)
            {
                var item = Array.Find(config.Catalogue, row => row?.Furniture != null && row.Furniture.Id == saved.FurnitureId);
                var order = new Order(item, saved.ArrivalDay) { Slot = saved.Slot };
                orders.Add(order);
                if (saved.HasParcel) CreateParcel(order);
            }
            if (state.PlayerParcel >= 0) CarryOnPlayer(orders[state.PlayerParcel]);
            // Employees claim their original parcel after their actors and grips have been restored.
        }
    }
}
