using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonVisitorPose
    {
        internal enum Kind { None, Photograph, Selfie, GroupPhotographer, GroupMember, Read, Discard, Sit }

        private readonly struct Arm
        {
            private readonly Transform upper, elbow;
            public readonly Transform Hand;
            public Vector3 Grip => Hand.position + (Hand.position - elbow.position).normalized * .055f;
            public bool IsValid => upper != null && elbow != null && Hand != null;

            public Arm(Transform upper, Transform elbow, Transform hand)
            {
                this.upper = upper;
                this.elbow = elbow;
                Hand = hand;
            }

            public void Reach(Vector3 point, float strength)
            {
                if (!IsValid) return;
                var origin = upper.position;
                var delta = point - origin;
                float upperLength = Vector3.Distance(origin, elbow.position);
                float lowerLength = Vector3.Distance(elbow.position, Hand.position);
                if (upperLength < .01f || lowerLength < .01f || delta.sqrMagnitude < .0001f) return;
                var direction = delta.normalized;
                float length = Mathf.Clamp(delta.magnitude, Mathf.Abs(upperLength - lowerLength) + .005f,
                    upperLength + lowerLength - .005f);
                float along = (upperLength * upperLength - lowerLength * lowerLength + length * length) / (2f * length);
                var bend = Vector3.ProjectOnPlane(Vector3.down, direction).normalized;
                var joint = origin + direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
                Aim(upper, elbow.position, joint, strength);
                Aim(elbow, Hand.position, point, strength);
            }

            private static void Aim(Transform bone, Vector3 current, Vector3 target, float strength)
            {
                var correction = Quaternion.FromToRotation(current - bone.position, target - bone.position);
                bone.rotation = Quaternion.Slerp(Quaternion.identity, correction, strength) * bone.rotation;
            }
        }

        private readonly Transform body, head;
        private readonly Animator animator;
        private readonly AnimatorCullingMode idleCulling;
        private readonly Arm right, left;
        private readonly Material phoneBody, phoneScreen, cameraLens;
        private Transform phone, seat;
        private readonly Transform hips, leftThigh, leftCalf, leftFoot, rightThigh, rightCalf, rightFoot;
        private Light shutter;
        private Quaternion originalHead;
        private float elapsed, duration;
        private Vector3 lookAt;
        private TycoonCleaning cleaning;
        private TycoonCleaning.LitterDrop litter;
        public bool CanDiscard => right.IsValid;
        public Kind Activity { get; private set; }

        [System.Serializable]
        internal struct SavedPose
        {
            public Kind activity;
            public Vector3 lookAt;
            public Quaternion headRotation;
            public float elapsed, duration;
            // One-based index into the cleaning system's saved litterDrops. Zero means no held item.
            public int heldLitter;
        }

        internal SavedPose CaptureState()
        {
            if (Activity == Kind.None) return default;
            return new SavedPose
            {
                activity = Activity, lookAt = lookAt, headRotation = originalHead, elapsed = elapsed,
                duration = duration, heldLitter = litter != null ? cleaning.LitterDropIndex(litter) + 1 : 0
            };
        }

        internal void RestoreState(SavedPose saved, Transform bench, TycoonCleaning restoredCleaning)
        {
            if (saved.activity == Kind.None) return;
            seat = bench;
            Begin(saved.activity, saved.lookAt, saved.duration);
            originalHead = saved.headRotation;
            elapsed = saved.elapsed;
            if (saved.heldLitter > 0)
            {
                cleaning = restoredCleaning;
                litter = cleaning.FindLitterDrop(saved.heldLitter - 1);
                if (litter == null || litter.Released)
                    throw new System.InvalidOperationException("The saved visitor's unreleased litter could not be found.");
                litter.Item.SetParent(body, true);
            }
        }

        public TycoonVisitorPose(Transform body, Animator animator, Material phoneBody, Material phoneScreen, Material cameraLens)
        {
            this.body = body;
            this.animator = animator;
            if (animator != null) idleCulling = animator.cullingMode;
            this.phoneBody = phoneBody;
            this.phoneScreen = phoneScreen;
            this.cameraLens = cameraLens;
            Transform lUpper = null, lElbow = null, lHand = null, rUpper = null, rElbow = null, rHand = null;
            foreach (var bone in body.GetComponentsInChildren<Transform>())
            {
                switch (bone.name)
                {
                    case "Bip01 Pelvis": hips = bone; break;
                    case "Bip01 L Thigh": leftThigh = bone; break;
                    case "Bip01 L Calf": leftCalf = bone; break;
                    case "Bip01 L Foot": leftFoot = bone; break;
                    case "Bip01 R Thigh": rightThigh = bone; break;
                    case "Bip01 R Calf": rightCalf = bone; break;
                    case "Bip01 R Foot": rightFoot = bone; break;
                    case "Bip01 Head": head = bone; break;
                    case "Bip01 R UpperArm": rUpper = bone; break;
                    case "Bip01 R Forearm": rElbow = bone; break;
                    case "Bip01 R Hand": rHand = bone; break;
                    case "Bip01 L UpperArm": lUpper = bone; break;
                    case "Bip01 L Forearm": lElbow = bone; break;
                    case "Bip01 L Hand": lHand = bone; break;
                }
            }
            right = new Arm(rUpper, rElbow, rHand);
            left = new Arm(lUpper, lElbow, lHand);
        }

        public void Begin(Kind kind, Vector3 target, float seconds)
        {
            Activity = kind;
            lookAt = target;
            duration = seconds;
            elapsed = 0f;
            if (head != null) originalHead = Quaternion.Inverse(body.rotation) * head.rotation;
            if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            bool needsPhone = right.IsValid && (kind == Kind.Photograph || kind == Kind.Selfie || kind == Kind.GroupPhotographer);
            if (needsPhone && phone == null) MakePhone();
            if (phone != null) phone.gameObject.SetActive(needsPhone);
        }

        public void BeginSit(Transform bench)
        {
            seat = bench;
            body.rotation = bench.rotation;
            Begin(Kind.Sit, body.position + bench.forward, 4.2f);
        }

        private void ApplySitting()
        {
            if (seat == null || hips == null) return;
            hips.position = seat.TransformPoint(new Vector3(0f, .59f, .02f));
            BendLeg(leftThigh, leftCalf, leftFoot);
            BendLeg(rightThigh, rightCalf, rightFoot);
        }

        private void BendLeg(Transform thigh, Transform calf, Transform foot)
        {
            if (thigh == null || calf == null || foot == null) return;
            thigh.rotation = Quaternion.FromToRotation(calf.position - thigh.position, seat.forward) * thigh.rotation;
            calf.rotation = Quaternion.FromToRotation(foot.position - calf.position, Vector3.down) * calf.rotation;
        }

        public void BeginDiscard(TycoonCleaning cleaning, TycoonCleaning.LitterDrop drop)
        {
            this.cleaning = cleaning;
            litter = drop;
            Begin(Kind.Discard, drop.HitPoint, 1.48f);
            litter.Item.SetPositionAndRotation(right.Grip, body.rotation);
        }

        public void Tick(float delta)
        {
            elapsed += delta;
            if (litter != null && elapsed >= .91f)
            {
                cleaning.ReleaseLitter(litter);
                litter = null;
            }
            if (elapsed >= duration)
            {
                End();
                return;
            }
            var direction = lookAt - body.position;
            direction.y = 0f;
            if (Activity == Kind.Selfie) direction = -direction;
            if (direction.sqrMagnitude > .001f)
                body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(direction), delta * 460f);
        }

        public void Apply()
        {
            if (Activity == Kind.Sit)
            {
                ApplySitting();
                return;
            }
            if (Activity == Kind.Discard)
            {
                ApplyDiscard();
                return;
            }
            if (Activity == Kind.None || head == null) return;
            float blend = Mathf.Clamp01(Mathf.Min(elapsed, duration - elapsed) * 3.2f);
            if (Activity == Kind.Read)
            {
                var glance = lookAt - head.position;
                float pitch = Mathf.Clamp(-Mathf.Atan2(glance.y, new Vector2(glance.x, glance.z).magnitude) * Mathf.Rad2Deg, -20f, 33f);
                float scan = Mathf.Sin(elapsed * 2.8f) * 9f;
                head.rotation = Quaternion.AngleAxis(scan * blend, Vector3.up) *
                                Quaternion.AngleAxis(pitch * blend, body.right) * body.rotation * originalHead;
                return;
            }
            if (Activity == Kind.GroupMember)
            {
                var wave = head.position + body.right * (.28f + .075f * Mathf.Sin(elapsed * 6f)) +
                           body.forward * .14f - Vector3.up * .14f;
                right.Reach(wave, blend * .8f);
                return;
            }
            if (phone == null || right.Hand == null) return;
            bool selfie = Activity == Kind.Selfie;
            var target = head.position + body.forward * (selfie ? .53f : .27f) +
                         body.right * (selfie ? .21f : .07f) + Vector3.up * (selfie ? .06f : -.17f);
            right.Reach(target, blend);
            if (!selfie) left.Reach(target - body.right * .11f, blend);
            var grip = right.Grip + Vector3.up * .015f - body.right * .038f;
            phone.SetPositionAndRotation(grip, body.rotation);
            shutter.enabled = elapsed > 1.38f && elapsed < 1.53f;
        }

        private void ApplyDiscard()
        {
            float swing = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.33f, .88f, elapsed));
            var hand = body.position + Vector3.up * Mathf.Lerp(1.17f, .83f, swing) +
                body.right * Mathf.Lerp(.34f, .12f, swing) + body.forward * Mathf.Lerp(.10f, .60f, swing);
            float blend = Mathf.Clamp01(Mathf.Min(elapsed, duration - elapsed) * 4.8f);
            right.Reach(hand, blend);
            if (litter != null)
                litter.Item.SetPositionAndRotation(right.Grip, body.rotation * Quaternion.Euler(24f, 0f, swing * 75f));
        }

        public void End()
        {
            if (litter != null)
            {
                cleaning.CancelLitter(litter);
                litter = null;
            }
            Activity = Kind.None;
            if (animator != null) animator.cullingMode = idleCulling;
            if (phone != null) phone.gameObject.SetActive(false);
        }

        private void MakePhone()
        {
            phone = new GameObject("관람객 휴대전화").transform;
            phone.SetParent(right.Hand, false);
            TycoonFieldProps.AddPiece(phone, PrimitiveType.Cube, phoneBody, Vector3.zero, new Vector3(.145f, .076f, .014f));
            TycoonFieldProps.AddPiece(phone, PrimitiveType.Cube, phoneScreen,
                Vector3.back * .008f, new Vector3(.131f, .064f, .003f));
            TycoonFieldProps.AddPiece(phone, PrimitiveType.Sphere, cameraLens,
                new Vector3(.052f, .023f, .01f), new Vector3(.018f, .018f, .007f));
            TycoonFieldProps.AddPiece(phone, PrimitiveType.Sphere, cameraLens,
                new Vector3(-.055f, .022f, -.011f), new Vector3(.007f, .007f, .003f));
            var flash = new GameObject("찰칵");
            flash.transform.SetParent(phone, false);
            flash.transform.localPosition = new Vector3(.033f, .022f, .045f);
            shutter = flash.AddComponent<Light>();
            shutter.type = LightType.Point;
            shutter.range = 1.8f;
            shutter.intensity = 3f;
            shutter.enabled = false;
        }
    }
}
