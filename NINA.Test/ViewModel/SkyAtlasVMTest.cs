#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using Moq;
using NINA.Astrometry;
using NINA.Astrometry.Interfaces;
using NINA.Astrometry.RiseAndSet;
using NINA.Profile.Interfaces;
using NINA.ViewModel;
using NUnit.Framework;
using System;
using System.Reflection;
using System.Threading;

namespace NINA.Test.ViewModel {

    [TestFixture]
    public class SkyAtlasVMTest {

        [Test]
        public void IsAboveHorizonForDuration_DoesNotPopulateAltitudeChart() {
            var referenceDate = new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Local);
            var dso = new DeepSkyObject("Equator", new Coordinates(0, 0, Epoch.J2000, Coordinates.RAType.Hours), null);

            var result = SkyAtlasVM.IsAboveHorizonForDuration(
                dso,
                referenceDate,
                referenceDate,
                referenceDate.AddHours(3),
                latitude: 0,
                siderealTimeAtReferenceDate: 0,
                customHorizon: null,
                minimumDuration: 2,
                token: CancellationToken.None);

            result.Should().BeTrue();
            GetAltitudeCache(dso).Should().BeNull();
        }

        [Test]
        public void IsAboveHorizonForDuration_RejectsBelowHorizonWindow() {
            var referenceDate = new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Local);
            var dso = new DeepSkyObject("Equator", new Coordinates(0, 0, Epoch.J2000, Coordinates.RAType.Hours), null);

            var result = SkyAtlasVM.IsAboveHorizonForDuration(
                dso,
                referenceDate,
                referenceDate.AddHours(8),
                referenceDate.AddHours(10),
                latitude: 0,
                siderealTimeAtReferenceDate: 0,
                customHorizon: null,
                minimumDuration: 1,
                token: CancellationToken.None);

            result.Should().BeFalse();
            GetAltitudeCache(dso).Should().BeNull();
        }

        [Test]
        [Apartment(ApartmentState.STA)]
        [NonParallelizable]
        [TestCase(-1, 0)]
        [TestCase(5, 5)]
        [TestCase(-5, -5)]
        public void ReferenceDayChanged_OnlyThePreviousDayMovesToTheNewNight(int selectedDay, int expectedDay) {
            var today = NighttimeCalculator.GetReferenceDate(DateTime.Now);
            var calculator = new Mock<INighttimeCalculator>();
            var calculated = new ManualResetEventSlim();
            // Ends the background task of the constructor before it reads the database of the user
            calculator.Setup(x => x.Calculate(null)).Callback(calculated.Set).Throws<InvalidOperationException>();
            var sut = new SkyAtlasVM(Mock.Of<IProfileService>(), null, null, null, calculator.Object, null);
            calculated.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue();
            calculator.Setup(x => x.Calculate(It.IsAny<DateTime?>())).Returns((DateTime? date) => CreateNight(date ?? today));
            sut.NighttimeData = CreateNight(today);
            sut.FilterDate = today.AddDays(selectedDay);
            sut.SelectedAltitudeTimeFrom = CreateNight(sut.FilterDate).TwilightRiseAndSet.Set!.Value;

            calculator.Raise(x => x.OnReferenceDayChanged += null, EventArgs.Empty);

            var expected = today.AddDays(expectedDay);
            sut.FilterDate.Should().Be(expected);
            sut.NighttimeData.ReferenceDate.Should().Be(expected);
            sut.SelectedAltitudeTimeFrom.Should().Be(CreateNight(expected).TwilightRiseAndSet.Set!.Value);
            sut.AltitudeTimesFrom.Should().Contain(x => x.Key == sut.SelectedAltitudeTimeFrom);
        }

        private static NighttimeData CreateNight(DateTime date) {
            var night = new CustomRiseAndSet(date.AddHours(17), date.AddHours(7));
            return new NighttimeData(date, date, AstroUtil.MoonPhase.Unknown, null, night, night, night, night, night);
        }

        private static object? GetAltitudeCache(DeepSkyObject dso) {
            return typeof(SkyObjectBase)
                .GetField("_altitudes", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(dso);
        }
    }
}
