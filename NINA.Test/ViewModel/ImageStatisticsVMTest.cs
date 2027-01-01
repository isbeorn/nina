#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using Moq;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.ViewModel;
using Nito.AsyncEx;
using NUnit.Framework;
using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace NINA.Test.ViewModel {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class ImageStatisticsVMTest {
        private ImageStatisticsVM sut = null!;

        [SetUp]
        public void SetUp() {
            _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            sut = new ImageStatisticsVM(Mock.Of<IProfileService>());
        }

        [Test]
        public void UpdateStatistics_ImageOfTheHistoryIsOpenedAgain_ReleasesTheStatisticsBefore() {
            var analysis = new StarDetectionAnalysis();

            WeakReference before = Open(analysis);
            Open(analysis);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            before.IsAlive.Should().BeFalse("the image history keeps the analysis");
            GC.KeepAlive(analysis);
        }

        [Test]
        public void UpdateStatistics_StarsAreDetectedLater_ReportsTheChange() {
            var analysis = new StarDetectionAnalysis();
            Open(analysis);
            int changes = 0;
            sut.PropertyChanged += (_, e) => changes += e.PropertyName == "IsChanged" ? 1 : 0;

            analysis.HFR = 2;

            changes.Should().Be(1);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private WeakReference Open(IStarDetectionAnalysis analysis) {
            var image = new Mock<IImageData>();
            image.SetupGet(x => x.MetaData).Returns(new ImageMetaData());
            image.SetupGet(x => x.Properties).Returns(new ImageProperties(10, 10, 16, false, 0, 0));
            image.SetupGet(x => x.Statistics).Returns(new AsyncLazy<IImageStatistics>(() => Task.FromResult(Mock.Of<IImageStatistics>())));
            image.SetupGet(x => x.StarDetectionAnalysis).Returns(analysis);

            sut.UpdateStatistics(image.Object).GetAwaiter().GetResult();
            return new WeakReference(sut.Statistics);
        }
    }
}
