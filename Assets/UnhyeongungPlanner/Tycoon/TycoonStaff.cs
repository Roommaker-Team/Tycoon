using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonStaff
    {
        public enum Role { Cleaning, Delivery }
        public enum Zone { Gate, Courtyard, Porch }

        internal sealed class Employee
        {
            public Role Role;
            public Zone CleaningZone;
            public Zone AssignedZone => Role == Role.Delivery ? Zone.Gate : CleaningZone;
            public int Completed;
            public Transform Body, Hand, Forearm, UpperArm, Tool, Grip;
            public GameObject Broom, Mop, Bag;
            public TMP_Text Badge;
            public Animator Animator;
            public bool Walking, Carrying;
            public float TimeLeft, SearchIn;
            public Vector3 Approach;
            public TycoonCleaning.StaffJob CleaningJob;
            public Collider Parcel;
            public Object Target => Role == Role.Cleaning ? CleaningJob.Target : Parcel;
        }

        public const int Capacity = 2;
        private const float WalkSpeed = 2.1f;
        private const float WorkSeconds = 1.6f;
        private static readonly int Walking = Animator.StringToHash("Walking");
        // Cover the sidewalk and the autumn leaf patch inside the gatehouse, through its wall collection point.
        private static readonly Bounds GateArea = new Bounds(TycoonSitePlan.GateCenter + new Vector3(0f, .2f, -2.65f),
            new Vector3(12f, 1.1f, 11f));
        private static readonly Bounds CourtyardArea = new Bounds(new Vector3(-41.4f, .1f, -8.9f), new Vector3(9.6f, 1.2f, 11f));
        private static readonly Bounds PorchArea = new Bounds(new Vector3(-36.15f, 1.03f, -8.12f), new Vector3(2.45f, .66f, 3.35f));
        private readonly List<Employee> team = new List<Employee>(Capacity);
        private readonly HashSet<Object> claimed = new HashSet<Object>();
        private readonly TycoonOperationConfig config;
        private readonly TycoonOperations operations;
        private readonly TycoonCleaning cleaning;
        private readonly TycoonDelivery delivery;
        private readonly Transform parent, camera;
        private readonly TMP_FontAsset font;
        private Material mopHandle, mopFiber, bagMaterial;

        public IReadOnlyList<Employee> Team => team;

        public TycoonStaff(TycoonOperationConfig config, TycoonOperations operations, TycoonCleaning cleaning,
            TycoonDelivery delivery, Transform parent, Transform camera, TMP_FontAsset font)
        {
            this.config = config;
            this.operations = operations;
            this.cleaning = cleaning;
            this.delivery = delivery;
            this.parent = parent;
            this.camera = camera;
            this.font = font;
        }

        public bool CanHire => team.Count < Capacity && operations.Report != null && operations.Cash >= config.StaffHiringCost &&
            Array.Exists(config.VisitorPrefabs, prefab => prefab != null);

        public bool Hire(Role role)
        {
            if (!CanHire || !operations.TryPayForStaff(config.StaffHiringCost)) return false;
            team.Add(new Employee { Role = role, CleaningZone = role == Role.Cleaning ? Zone.Courtyard : Zone.Gate });
            return true;
        }

        public void ChangeRole(int index)
        {
            if (index >= team.Count) return;
            var employee = team[index];
            employee.Role = employee.Role == Role.Cleaning ? Role.Delivery : Role.Cleaning;
        }

        public void ChangeZone(int index)
        {
            if (index >= team.Count || team[index].Role != Role.Cleaning) return;
            var employee = team[index];
            employee.CleaningZone = (Zone)(((int)employee.CleaningZone + 1) % 3);
        }

        public void StartShift()
        {
            for (int i = 0; i < team.Count; ++i)
            {
                var employee = team[i];
                employee.Completed = 0;
                employee.SearchIn = .55f * i;
                if (employee.Body == null) MakeActor(employee, i);
                employee.Body.position = Home(employee, i);
                employee.Body.rotation = Quaternion.Euler(0f, 90f, 0f);
                employee.Badge.text = $"직원 {i + 1} · {RoleName(employee.Role)}";
                employee.Body.gameObject.SetActive(true);
            }
        }

        public void EndShift()
        {
            foreach (var employee in team)
            {
                if (employee.Body == null) continue;
                ResetWork(employee);
                employee.Body.gameObject.SetActive(false);
            }
            claimed.Clear();
        }

        public void Tick(float delta)
        {
            foreach (var employee in team)
            {
                if (employee.Body == null || !employee.Body.gameObject.activeSelf) continue;
                if (employee.Role == Role.Cleaning) TickCleaning(employee, delta);
                else TickDelivery(employee, delta);
            }
        }

        public void ApplyPoses()
        {
            foreach (var employee in team)
            {
                if (employee.Body == null || !employee.Body.gameObject.activeSelf) continue;
                var badgeFacing = employee.Badge.transform.position - camera.position;
                if (badgeFacing.sqrMagnitude > .01f)
                    employee.Badge.transform.rotation = Quaternion.LookRotation(badgeFacing);
                if (employee.Hand == null || (employee.TimeLeft <= 0 && !employee.Carrying)) continue;
                var body = employee.Body;
                float sweep = Mathf.Sin(employee.TimeLeft * 8f) * .18f;
                var goal = body.position + body.forward * (employee.Carrying ? .39f : .48f) +
                    body.right * (employee.Carrying ? .21f : sweep + .13f) + Vector3.up * (employee.Carrying ? 1.06f : .94f);
                var elbow = Vector3.Lerp(employee.UpperArm.position, goal, .54f) - Vector3.up * .17f;
                AimBone(employee.UpperArm, employee.Forearm.position, elbow);
                AimBone(employee.Forearm, employee.Hand.position, goal);
                if (!employee.Carrying && employee.Tool.gameObject.activeSelf)
                    employee.Tool.SetPositionAndRotation(employee.Hand.position + Vector3.down * .20f,
                        body.rotation * Quaternion.Euler(23f, 0, sweep * 68f));
            }
        }

        public static string RoleName(Role role) => role == Role.Cleaning ? "청소" : "물류";

        public static string ZoneName(Zone zone) => zone switch
        {
            Zone.Gate => "정문",
            Zone.Courtyard => "노안당 마당",
            _ => "노안당 마루"
        };

        public void Dispose()
        {
            EndShift();
            if (mopHandle != null) Object.Destroy(mopHandle);
            if (mopFiber != null) Object.Destroy(mopFiber);
            if (bagMaterial != null) Object.Destroy(bagMaterial);
        }

        private void TickCleaning(Employee employee, float delta)
        {
            if (employee.CleaningJob.Target == null || !cleaning.StaffJobAvailable(employee.CleaningJob))
            {
                ResetWork(employee);
                if (!ReadyToSearch(employee, delta) ||
                    !cleaning.FindStaffJob(Area(employee.CleaningZone), employee.Body.position, claimed, out var job, out var approach)) return;
                employee.CleaningJob = job;
                employee.Approach = approach;
                claimed.Add(job.Target);
            }
            if (!Move(employee, employee.Approach, delta)) return;
            if (employee.TimeLeft <= 0f)
            {
                Face(employee, employee.CleaningJob.Point);
                employee.TimeLeft = WorkSeconds;
                employee.Tool.gameObject.SetActive(true);
                bool bagsLeaves = cleaning.StaffBagsLeaves(employee.CleaningJob);
                employee.Broom.SetActive(employee.CleaningJob.Kind == TycoonCleaning.Job.Leaves && !bagsLeaves);
                employee.Mop.SetActive(employee.CleaningJob.Kind == TycoonCleaning.Job.Dirt);
                employee.Bag.SetActive(bagsLeaves || employee.CleaningJob.Kind == TycoonCleaning.Job.Bin ||
                    employee.CleaningJob.Kind == TycoonCleaning.Job.Litter);
            }
            employee.TimeLeft -= delta;
            cleaning.ShowStaffLeafWork(employee.CleaningJob, 1f - Mathf.Clamp01(employee.TimeLeft / WorkSeconds));
            if (employee.TimeLeft > 0f) return;
            if (cleaning.CompleteStaffJob(employee.CleaningJob)) employee.Completed++;
            ResetWork(employee);
        }

        private void TickDelivery(Employee employee, float delta)
        {
            if (employee.Carrying)
            {
                if (!Move(employee, config.DeliveryHandoff, delta)) return;
                if (delivery.ReceiveFromStaff(employee.Grip)) employee.Completed++;
                ResetWork(employee);
                return;
            }

            if (employee.Parcel == null || !delivery.ParcelsAvailable(employee.Parcel))
            {
                ResetWork(employee);
                if (!ReadyToSearch(employee, delta)) return;
                employee.Parcel = delivery.NextStaffParcel(claimed);
                if (employee.Parcel == null) return;
                claimed.Add(employee.Parcel);
            }
            var pickup = delivery.StaffPickupPoint;
            if (!Move(employee, pickup, delta)) return;
            Face(employee, employee.Parcel.transform.position);
            employee.Carrying = delivery.PickUpForStaff(employee.Parcel, employee.Grip);
            if (!employee.Carrying) ResetWork(employee);
        }

        private void ResetWork(Employee employee)
        {
            var target = employee.Target;
            if (!ReferenceEquals(target, null)) claimed.Remove(target);
            if (employee.Carrying) delivery.ReturnFromStaff(employee.Grip);
            employee.Carrying = false;
            employee.Parcel = null;
            if (employee.TimeLeft > 0f) cleaning.CancelStaffLeafWork(employee.CleaningJob);
            employee.CleaningJob = default;
            employee.TimeLeft = 0;
            employee.Tool.gameObject.SetActive(false);
            SetWalking(employee, false);
        }

        private static bool ReadyToSearch(Employee employee, float delta)
        {
            employee.SearchIn -= delta;
            if (employee.SearchIn > 0f) return false;
            employee.SearchIn = .38f;
            return true;
        }

        private static Bounds Area(Zone zone) => zone switch
        {
            Zone.Gate => GateArea,
            Zone.Courtyard => CourtyardArea,
            _ => PorchArea
        };

        private Vector3 Home(Employee employee, int index)
        {
            if (employee.Role == Role.Delivery) return config.DeliveryHandoff + new Vector3(-1.15f - .65f * index, 0f, -.25f);
            return employee.CleaningZone switch
            {
                Zone.Gate => TycoonSitePlan.GateCenter + new Vector3(.75f + .65f * index, 0f, -3.8f),
                Zone.Courtyard => new Vector3(-42.15f - .65f * index, 0, -10.8f),
                _ => new Vector3(-36.7f + .42f * index, .942f, -8.23f)
            };
        }

        private static bool Move(Employee employee, Vector3 point, float delta)
        {
            var offset = point - employee.Body.position;
            offset.y = 0f;
            if (offset.sqrMagnitude < .012f)
            {
                SetWalking(employee, false);
                return true;
            }
            Face(employee, point);
            employee.Body.position = Vector3.MoveTowards(employee.Body.position, point, WalkSpeed * delta);
            SetWalking(employee, true);
            return false;
        }

        private static void Face(Employee employee, Vector3 point)
        {
            var direction = point - employee.Body.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > .001f) employee.Body.rotation = Quaternion.LookRotation(direction);
        }

        private static void SetWalking(Employee employee, bool walking)
        {
            if (employee.Walking == walking) return;
            employee.Walking = walking;
            if (employee.Animator != null) employee.Animator.SetBool(Walking, walking);
        }

        private static void AimBone(Transform bone, Vector3 current, Vector3 desired)
        {
            bone.rotation = Quaternion.FromToRotation(current - bone.position, desired - bone.position) * bone.rotation;
        }

        private void MakeActor(Employee employee, int index)
        {
            var prefabs = Array.FindAll(config.VisitorPrefabs, prefab => prefab != null);
            var actor = Object.Instantiate(prefabs[(index + 2) % prefabs.Length], parent);
            employee.Body = actor.transform;
            actor.name = $"직원 {index + 1}";
            employee.Animator = actor.GetComponentInChildren<Animator>();
            foreach (var bone in actor.GetComponentsInChildren<Transform>())
            {
                if (bone.name == "Bip01 R UpperArm") employee.UpperArm = bone;
                else if (bone.name == "Bip01 R Forearm") employee.Forearm = bone;
                else if (bone.name == "Bip01 R Hand") employee.Hand = bone;
            }
            if (employee.UpperArm == null || employee.Forearm == null) employee.Hand = null;

            var nameTag = new GameObject("직원 역할", typeof(TextMeshPro));
            nameTag.transform.SetParent(employee.Body, false);
            nameTag.transform.localPosition = Vector3.up * 2.12f;
            nameTag.transform.localScale = Vector3.one * .1f;
            employee.Badge = nameTag.GetComponent<TextMeshPro>();
            employee.Badge.font = font == null ? employee.Badge.font : font;
            employee.Badge.alignment = TextAlignmentOptions.Center;
            employee.Badge.fontSize = 14f;
            employee.Badge.color = new Color(1f, .83f, .44f);
            employee.Badge.rectTransform.sizeDelta = new Vector2(15f, 3f);
            employee.Badge.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            employee.Grip = new GameObject("직원 운반 위치").transform;
            employee.Grip.SetParent(employee.Body, false);
            employee.Grip.localPosition = new Vector3(.04f, 1.11f, .43f);
            employee.Tool = new GameObject("직원 청소 도구").transform;
            employee.Tool.SetParent(employee.Body, false);
            employee.Tool.localPosition = new Vector3(.18f, .83f, .28f);
            if (mopHandle == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                mopHandle = new Material(shader) { color = new Color(.38f, .22f, .11f) };
                mopFiber = new Material(shader) { color = new Color(.78f, .76f, .65f) };
                bagMaterial = new Material(shader) { color = new Color(.13f, .21f, .17f) };
            }
            employee.Broom = cleaning.CreateBroom(employee.Tool).gameObject;
            employee.Mop = MakeLongTool(employee.Tool, mopFiber, new Vector3(.29f, .07f, .14f));
            employee.Bag = TycoonFieldProps.AddPiece(employee.Tool, PrimitiveType.Sphere, bagMaterial,
                Vector3.down * .15f, new Vector3(.27f, .34f, .24f)).gameObject;
            employee.Tool.gameObject.SetActive(false);
        }

        private GameObject MakeLongTool(Transform parent, Material material, Vector3 size)
        {
            var root = new GameObject("손잡이와 청소 도구");
            root.transform.SetParent(parent, false);
            TycoonFieldProps.AddPiece(root.transform, PrimitiveType.Cylinder, mopHandle, new Vector3(0f, -.13f, 0f),
                new Vector3(.035f, .54f, .035f));
            TycoonFieldProps.AddPiece(root.transform, PrimitiveType.Cube, material, new Vector3(0f, -.67f, 0f), size);
            return root;
        }
    }
}
