using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Unhyeongung.Placement;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonDelivery
    {
        private sealed class Order
        {
            public readonly TycoonOperationConfig.StockItem Item;
            public readonly int ArrivalDay;
            public int Slot;
            public BoxCollider Parcel;
            public Transform Courier;

            public Order(TycoonOperationConfig.StockItem item, int arrivalDay)
            {
                Item = item;
                ArrivalDay = arrivalDay;
            }
        }

        private const int Capacity = 6;
        private const float DrivingSpeed = 3.4f;
        private const float MarkSize = 1.5f;
        private readonly List<Order> orders = new List<Order>(Capacity);
        private readonly TycoonOperationConfig config;
        private readonly TycoonOperations operations;
        private readonly Transform deliveryRoot, carryView;
        private readonly Material cardboard, tape, paint;
        private readonly TycoonDeliveryVehicle truck;
        private readonly BoxCollider receivingTarget;
        private Order carried;
        private float untilDispatch, openTailgate;
        private bool driving, parked;

        public bool IsCarrying => carried != null;
        public int RemainingCapacity => Capacity - orders.Count;

        public TycoonDelivery(TycoonOperationConfig config, TycoonOperations operations, Transform parent, Transform carryView, TMP_FontAsset font)
        {
            this.config = config;
            this.operations = operations;
            this.carryView = carryView;
            untilDispatch = config.DeliveryDelay;
            if (config.DeliveryTruck == null) return;

            var root = new GameObject("가구 배송");
            deliveryRoot = root.transform;
            deliveryRoot.SetParent(parent, false);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            cardboard = new Material(shader) { color = new Color(.60f, .39f, .20f) };
            tape = new Material(shader) { color = new Color(.84f, .69f, .42f) };
            paint = new Material(shader) { color = new Color(.85f, .66f, .25f) };
            truck = Object.Instantiate(config.DeliveryTruck, deliveryRoot);
            truck.name = "가구 배송 트럭";
            truck.gameObject.SetActive(false);

            var target = new GameObject("가구 인수 구역");
            target.transform.SetParent(deliveryRoot, false);
            target.transform.position = config.DeliveryHandoff;
            receivingTarget = target.AddComponent<BoxCollider>();
            receivingTarget.isTrigger = true;
            receivingTarget.size = new Vector3(MarkSize, .19f, MarkSize);
            receivingTarget.center = Vector3.up * .095f;
            for (int i = -1; i <= 1; i += 2)
            {
                TycoonFieldProps.AddPiece(target.transform, PrimitiveType.Cube, paint,
                    new Vector3(0, .013f, i * MarkSize * .5f), new Vector3(MarkSize, .018f, .065f));
                TycoonFieldProps.AddPiece(target.transform, PrimitiveType.Cube, paint,
                    new Vector3(i * MarkSize * .5f, .013f, 0), new Vector3(.065f, .018f, MarkSize));
            }
            var label = new GameObject("인수 구역 표기", typeof(RectTransform), typeof(TextMeshPro));
            label.transform.SetParent(target.transform, false);
            label.transform.localPosition = Vector3.up * .035f;
            label.transform.localRotation = Quaternion.Euler(90f, -90f, 0f);
            label.transform.localScale = Vector3.one * .095f;
            var text = label.GetComponent<TextMeshPro>();
            if (font != null) text.font = font;
            text.text = "인수 구역";
            text.fontSize = 20f;
            text.color = new Color(.94f, .82f, .45f);
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(14f, 5f);
            target.SetActive(false);
        }

        public int Pending(FurnitureDefinition furniture)
        {
            int count = 0;
            foreach (var order in orders)
                if (order.Item.Furniture == furniture) count++;
            return count;
        }

        public bool CanOrder(TycoonOperationConfig.StockItem item, int day) =>
            truck != null && RemainingCapacity > 0 && operations.Report?.Day == day && operations.Cash >= item.Price;

        public bool TryOrder(TycoonOperationConfig.StockItem item, int day)
        {
            if (!CanOrder(item, day) || !operations.TryPayForOrder(item.Price)) return false;
            orders.Add(new Order(item, day + 1));
            return true;
        }

        public void Tick(float delta, int day, bool open)
        {
            if (truck == null) return;
            if (driving)
            {
                var previous = truck.transform.position;
                var next = Vector3.MoveTowards(previous, config.DeliveryParking, DrivingSpeed * delta);
                truck.transform.position = next;
                truck.Roll(Vector3.Distance(previous, next));
                if (next != config.DeliveryParking) return;
                driving = false;
                receivingTarget.gameObject.SetActive(true);
            }
            if (parked) return;
            if (truck.gameObject.activeSelf)
            {
                openTailgate = Mathf.MoveTowards(openTailgate, 1f, delta * 2f);
                truck.SetTailgate(openTailgate);
                parked = openTailgate >= 1f;
                return;
            }
            if (!open || !orders.Exists(order => order.ArrivalDay <= day)) return;
            untilDispatch -= delta;
            if (untilDispatch <= 0f) Dispatch(day);
        }

        public void StartNextDay()
        {
            untilDispatch = config.DeliveryDelay;
            openTailgate = 0f;
            driving = parked = false;
            carried = null;
            foreach (var order in orders)
            {
                if (order.Parcel == null) continue;
                order.Parcel.gameObject.SetActive(false);
                Object.Destroy(order.Parcel.gameObject);
                order.Parcel = null;
                order.Courier = null;
            }
            if (truck == null) return;
            truck.gameObject.SetActive(false);
            receivingTarget.gameObject.SetActive(false);
        }

        public string Status(int day)
        {
            if (IsCarrying) return $"{carried.Item.Furniture.DisplayName} 운반 중 · 인수 구역을 조준해 E";
            if (driving) return "가구 배송 트럭이 정문 앞에 도착 중입니다.";
            if (!parked && truck != null && truck.gameObject.activeSelf) return "정차 완료 · 짐칸을 여는 중입니다.";
            if (parked)
            {
                int count = 0;
                foreach (var order in orders)
                    if (order.Parcel != null) count++;
                if (count > 0) return $"배송 도착 · 정문 밖에서 하역할 물품 {count}개";
                if (orders.Count == 0) return "오늘 물품 인수 완료 · 폐장 후 배치 가능";
            }
            if (orders.Exists(order => order.ArrivalDay <= day)) return "배송 예정 · 개장 중 정문 밖에 도착";
            return orders.Count > 0 ? $"{day + 1}일차 개장 중 가구 배송 예정" : null;
        }

        public bool TryInteract(Collider hit, bool use, out string label)
        {
            label = null;
            if (!parked) return false;
            if (hit == receivingTarget && carried != null)
            {
                label = "E  인수 구역에 상자 내려놓기";
                if (!use) return true;
                var order = carried;
                carried = null;
                CompleteReceipt(order);
                label = $"{order.Item.Furniture.DisplayName} 인수 완료";
                return true;
            }
            if (carried != null && hit == truck.Deck)
            {
                label = "E  상자를 짐칸에 되돌려 놓기";
                if (!use) return true;
                PlaceInBed(carried);
                carried = null;
                return true;
            }
            var parcel = orders.Find(order => order.Parcel == hit && order.Parcel.enabled);
            if (parcel == null) return false;
            label = carried == null ? $"E  {parcel.Item.Furniture.DisplayName} 상자 들기" : "운반 중인 상자를 먼저 내려놓으세요.";
            if (!use || carried != null) return true;
            CarryOnPlayer(parcel);
            return true;
        }

        private void CarryOnPlayer(Order order)
        {
            carried = order;
            order.Parcel.enabled = false;
            var box = order.Parcel.transform;
            box.SetParent(carryView, false);
            box.localPosition = new Vector3(.31f, -.34f, .68f);
            box.localRotation = Quaternion.Euler(9f, -12f, -5f);
        }

        public Vector3 StaffPickupPoint => truck.transform.position - truck.transform.forward * 4.25f;

        public bool ParcelsAvailable(Collider parcel) => parked && parcel != null && parcel.enabled &&
            orders.Exists(order => order.Parcel == parcel);

        public Collider NextStaffParcel(HashSet<Object> claimed)
        {
            if (!parked) return null;
            foreach (var order in orders)
                if (order.Parcel != null && order.Parcel.enabled && !claimed.Contains(order.Parcel)) return order.Parcel;
            return null;
        }

        public bool PickUpForStaff(Collider parcel, Transform courier)
        {
            if (!parked || parcel == null || !parcel.enabled || courier == null) return false;
            var order = orders.Find(item => item.Parcel == parcel);
            if (order == null) return false;
            order.Courier = courier;
            order.Parcel.enabled = false;
            order.Parcel.transform.SetParent(courier, false);
            order.Parcel.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            return true;
        }

        public bool ReceiveFromStaff(Transform courier)
        {
            if (courier == null) return false;
            var order = orders.Find(item => item.Courier == courier);
            if (order == null) return false;
            CompleteReceipt(order);
            return true;
        }

        public void ReturnFromStaff(Transform courier)
        {
            if (courier == null) return;
            var order = orders.Find(item => item.Courier == courier);
            if (order != null) PlaceInBed(order);
        }

        private void CompleteReceipt(Order order)
        {
            orders.Remove(order);
            order.Parcel.gameObject.SetActive(false);
            Object.Destroy(order.Parcel.gameObject);
            operations.ReceiveFurniture(order.Item.Furniture);
        }

        public void Dispose()
        {
            if (carried != null && carried.Parcel != null) Object.Destroy(carried.Parcel.gameObject);
            if (deliveryRoot != null) Object.Destroy(deliveryRoot.gameObject);
            if (cardboard != null) Object.Destroy(cardboard);
            if (tape != null) Object.Destroy(tape);
            if (paint != null) Object.Destroy(paint);
        }

        private void Dispatch(int day)
        {
            var direction = config.DeliveryParking - config.DeliveryStart;
            truck.transform.SetPositionAndRotation(config.DeliveryStart, Quaternion.LookRotation(direction));
            truck.gameObject.SetActive(true);
            truck.SetTailgate(0f);
            driving = true;
            int slot = 0;
            foreach (var order in orders)
            {
                if (order.ArrivalDay > day) continue;
                order.Slot = slot++;
                CreateParcel(order);
            }
        }

        private void CreateParcel(Order order)
        {
            var parcel = new GameObject(order.Item.Furniture.DisplayName + " 상자");
            order.Parcel = parcel.AddComponent<BoxCollider>();
            order.Parcel.isTrigger = true;
            order.Parcel.size = new Vector3(.45f, .39f, .38f);
            TycoonFieldProps.AddPiece(parcel.transform, PrimitiveType.Cube, cardboard,
                Vector3.zero, order.Parcel.size);
            TycoonFieldProps.AddPiece(parcel.transform, PrimitiveType.Cube, tape,
                Vector3.up * .196f, new Vector3(.08f, .006f, .381f));
            TycoonFieldProps.AddPiece(parcel.transform, PrimitiveType.Cube, tape,
                Vector3.back * .191f + Vector3.up * .067f, new Vector3(.17f, .1f, .005f));
            PlaceInBed(order);
        }

        private void PlaceInBed(Order order)
        {
            order.Courier = null;
            var box = order.Parcel.transform;
            box.SetParent(truck.Cargo, false);
            float side = order.Slot % 2 == 0 ? -.24f : .24f;
            box.localPosition = new Vector3(side, .196f, (order.Slot / 2 - 1) * .405f);
            box.localRotation = Quaternion.identity;
            order.Parcel.enabled = true;
        }
    }
}
