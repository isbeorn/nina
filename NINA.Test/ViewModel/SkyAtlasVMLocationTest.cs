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
using NINA.Core.Utility;
using NINA.Profile.Interfaces;
using NINA.ViewModel;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace NINA.Test.ViewModel {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class SkyAtlasVMLocationTest {

        [Test]
        public void LocationChanged_RefreshesTheNightOnceAndKeepsTheOtherFilterLists() {
            var today = NighttimeCalculator.GetReferenceDate(DateTime.Now);
            var profileService = new Mock<IProfileService>();
            var calculator = new Mock<INighttimeCalculator>();
            var calculated = new ManualResetEventSlim();
            // Ends the background task of the constructor before it reads the database of the user
            calculator.Setup(x => x.Calculate(null)).Callback(calculated.Set).Throws<InvalidOperationException>();
            var sut = new SkyAtlasVM(profileService.Object, null, null, null, calculator.Object, null);
            calculated.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue();
            var night = new CustomRiseAndSet(today.AddHours(17), today.AddHours(7));
            var newNight = new NighttimeData(today, today, AstroUtil.MoonPhase.Unknown, null, night, night, night, night, night);
            calculator.Setup(x => x.Calculate(It.IsAny<DateTime?>())).Returns(newNight);
            sut.Constellations = new AsyncObservableCollection<string>(["", "And"]);
            sut.ObjectTypes.Add(new DSOObjectType("Galaxy") { Selected = true });
            sut.SelectedConstellation = "And";
            sut.SelectedMinimumAltitudeDegrees = 30;
            var changes = new List<string?>();
            sut.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

            profileService.Raise(x => x.LocationChanged += null, EventArgs.Empty);

            changes.Count(x => x == nameof(sut.MinimumAltitudeDegrees)).Should().Be(1);
            changes.Should().NotContain([nameof(sut.Constellations), nameof(sut.RAFrom), nameof(sut.SizesFrom), nameof(sut.MoonDistanceDegrees)]);
            sut.ObjectTypes.Should().ContainSingle().Which.Selected.Should().BeFalse();
            sut.SelectedConstellation.Should().BeEmpty();
            sut.SelectedMinimumAltitudeDegrees.Should().Be(0);
            sut.NighttimeData.Should().BeSameAs(newNight);
            sut.SelectedAltitudeTimeFrom.Should().Be(night.Set!.Value);
            sut.AltitudeTimesFrom.Should().Contain(x => x.Key == night.Set);
        }
    }
}
