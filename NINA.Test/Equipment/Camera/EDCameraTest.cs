#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using EDSDKLib;
using FluentAssertions;
using Moq;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using System.Reflection;

namespace NINA.Test.Equipment.Camera {

    [TestFixture]
    public class EDCameraTest {

        [Test]
        public void Reconnect_KeepsOneHandlerPerEvent() {
            var camera = new EDCamera(IntPtr.Zero, new EDSDK.EdsDeviceInfo(), Mock.Of<IProfileService>(), Mock.Of<IExposureDataFactory>());
            MethodInfo subscribe = typeof(EDCamera).GetMethod("SubscribeEvents", BindingFlags.Instance | BindingFlags.NonPublic)!;

            for (int i = 0; i < 2; i++) {
                try { subscribe.Invoke(camera, null); } catch (TargetInvocationException ex) when (ex.InnerException is DllNotFoundException) { }
            }

            foreach (string name in new[] { "SDKObjectEvent", "SDKStateEvent", "SDKPropertyEvent" }) {
                var handlers = (Delegate)typeof(EDCamera).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(camera)!;
                handlers.GetInvocationList().Should().ContainSingle(name);
            }
        }
    }
}
