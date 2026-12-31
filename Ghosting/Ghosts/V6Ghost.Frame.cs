using TNRD.Zeepkist.GTR.Ghosting.Recording;
using UnityEngine;

namespace TNRD.Zeepkist.GTR.Ghosting.Ghosts;

public partial class V6Ghost
{
    public readonly struct Frame : IFrame
    {
        public Frame(
            float time,
            Vector3 position,
            Quaternion rotation,
            float speed,
            float steering,
            InputFlags inputFlags,
            SoapboxFlags soapboxFlags,
            bool ragdollState,
            Vector3? ragdollPosition,
            Quaternion? ragdollRotation,
            int? cameraType = null,
            int? deviceType = null)
        {
            CameraType = cameraType;
            DeviceType = deviceType is > 0 and <= (int)Recording.Data.DrivingDevice.All ? deviceType : null;
            Time = time;
            Position = position;
            Rotation = rotation;
            Speed = speed;
            Steering = steering;
            InputFlags = inputFlags;
            SoapboxFlags = soapboxFlags;
            RagdollState = ragdollState;
            RagdollPosition = ragdollPosition;
            RagdollRotation = ragdollRotation;
        }

        public int? CameraType { get; }
        public int? DeviceType { get; }
        public float Time { get; }
        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public float Speed { get; }
        public float Steering { get; }
        public InputFlags InputFlags { get; }
        public SoapboxFlags SoapboxFlags { get; }
        public bool RagdollState { get; }
        public Vector3? RagdollPosition { get; }
        public Quaternion? RagdollRotation { get; }
    }
}
