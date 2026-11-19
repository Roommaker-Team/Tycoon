using System;
using UnityEngine;

namespace Unhyeongung.Tycoon
{
    public sealed class TycoonDeliveryVehicle : MonoBehaviour
    {
        [SerializeField] private Transform cargo;
        [SerializeField] private Collider deck;
        [SerializeField] private Transform tailgate;
        [SerializeField] private Vector3 tailgateOpenRotation;
        [SerializeField] private Transform[] wheels = Array.Empty<Transform>();
        [SerializeField] private float wheelRadius = .32f;

        private Quaternion tailgateClosed;
        public Transform Cargo => cargo;
        public Collider Deck => deck;

        private void Awake()
        {
            if (tailgate != null) tailgateClosed = tailgate.localRotation;
        }

        public void Roll(float distance)
        {
            float angle = distance / wheelRadius * Mathf.Rad2Deg;
            foreach (var wheel in wheels)
                wheel.Rotate(transform.right, angle, Space.World);
        }

        public void SetTailgate(float open)
        {
            if (tailgate == null) return;
            tailgate.localRotation = Quaternion.Slerp(tailgateClosed,
                tailgateClosed * Quaternion.Euler(tailgateOpenRotation), open);
        }
    }
}
