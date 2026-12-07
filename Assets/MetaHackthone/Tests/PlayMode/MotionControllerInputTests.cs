using System;
using System.Collections;
using NUnit.Framework;
using PhysicalAssembly.MetaXR;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.XR;
using UnityEngine.TestTools;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace PhysicalAssembly.Tests
{
    public class MotionControllerInputTests
    {
        [UnityTest] public IEnumerator QuestTouch() => CheckProfile(typeof(OculusTouchControllerProfile.OculusTouchController));
        [UnityTest] public IEnumerator Pico4() => CheckProfile(typeof(PICO4ControllerProfile.PICO4TouchController));
        [UnityTest] public IEnumerator Pico4Ultra() => CheckProfile(typeof(PICO4UltraControllerProfile.PICO4UltraController));

        static IEnumerator CheckProfile(Type profile)
        {
            // The runtime normally assigns offsets to the profile when enumerating the physical device.
            // Supply disjoint pose and button regions for this virtual device.
            const string binding="TestMotionControllerProfile", layout="TestMotionController";
            InputSystem.RegisterLayout(profile,binding);
            InputSystem.RegisterLayout(@"{
                ""name"":""TestMotionController"", ""extend"":""TestMotionControllerProfile"", ""controls"":[
                  {""name"":""devicePose"",""offset"":0}, {""name"":""pointer"",""offset"":80},
                  {""name"":""trigger"",""offset"":160}, {""name"":""grip"",""offset"":164}
                ]}");
            var device=InputSystem.AddDevice(layout);
            var origin=new GameObject("Controller test origin");
            try
            {
                InputSystem.SetDeviceUsage(device,UnityEngine.InputSystem.CommonUsages.LeftHand);
                origin.transform.SetPositionAndRotation(new Vector3(2,1,4),Quaternion.Euler(0,70,0));
                var grip=device.GetChildControl<PoseControl>("devicePose");
                var aim=device.GetChildControl<PoseControl>("pointer");
                var trigger=device.GetChildControl<AxisControl>("trigger");
                var squeeze=device.GetChildControl<AxisControl>("grip");
                const InputTrackingState tracked=InputTrackingState.Position|InputTrackingState.Rotation;
                var pose=new PoseState(true,tracked,new Vector3(.1f,.3f,.2f),Quaternion.identity,default,default);
                var pointer=new PoseState(true,tracked,new Vector3(.1f,.3f,.24f),Quaternion.Euler(20,10,0),default,default);
                InputState.Change(grip,pose); InputState.Change(aim,pointer);
                yield return null;
                Assert.True(MotionControllerInput.TryRead(true,origin.transform,out var sample));
                Assert.Less(Vector3.Distance(origin.transform.TransformPoint(pose.position),sample.GripPose.position),.0001f);
                Assert.Less(Quaternion.Angle(origin.transform.rotation*pointer.rotation,sample.AimPose.rotation),.01f);
                Assert.False(sample.TriggerHeld); Assert.False(sample.GripHeld);
                InputState.Change(trigger,1f); yield return null;
                Assert.True(MotionControllerInput.TryReadLocal(true,out sample));
                Assert.True(sample.TriggerDown); Assert.True(sample.TriggerHeld); Assert.False(sample.GripHeld);
                InputState.Change(squeeze,1f); yield return null;
                Assert.True(MotionControllerInput.TryReadLocal(true,out sample));
                Assert.False(sample.TriggerDown); Assert.True(sample.GripHeld);
                InputState.Change(grip,default(PoseState)); yield return null;
                Assert.False(MotionControllerInput.TryReadLocal(true,out _));
                InputState.Change(grip,pose); yield return null;
                Assert.True(MotionControllerInput.TryReadLocal(true,out sample));
                Assert.False(sample.TriggerHeld); Assert.False(sample.GripHeld);
                InputState.Change(trigger,0f); InputState.Change(squeeze,0f); yield return null;
                Assert.True(MotionControllerInput.TryReadLocal(true,out _));
                InputState.Change(squeeze,1f); yield return null;
                Assert.True(MotionControllerInput.TryReadLocal(true,out sample));
                Assert.True(sample.GripHeld); Assert.False(sample.TriggerHeld);
            }
            finally
            {
                InputSystem.RemoveDevice(device); InputSystem.RemoveLayout(layout); InputSystem.RemoveLayout(binding);
                UnityEngine.Object.Destroy(origin);
            }
        }
    }
}
