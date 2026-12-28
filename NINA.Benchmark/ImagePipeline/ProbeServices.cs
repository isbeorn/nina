#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Interfaces;
using NINA.Core.Utility;
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Profile;
using NINA.Profile.Interfaces;
using System.Globalization;

namespace NINA.Benchmark.ImagePipeline {

    /// <summary>
    /// The production factories with the built-in detector and annotator on top of an in-memory default profile.
    /// </summary>
    internal sealed class ProbeServices {

        public ProbeServices() {
            var detectors = new FixedSelector<IStarDetection>(StarDetection);
            var annotators = new FixedSelector<IStarAnnotator>(StarAnnotator);
            Images = new ImageDataFactory(Profile, detectors, annotators);
            Exposures = new ExposureDataFactory(Images, Profile, detectors, annotators);
        }

        public InMemoryProfileService Profile { get; } = new();

        public StarDetection StarDetection { get; } = new();

        public StarAnnotator StarAnnotator { get; } = new();

        public ImageDataFactory Images { get; }

        public ExposureDataFactory Exposures { get; }
    }

    internal sealed class FixedSelector<T> : IPluggableBehaviorSelector<T> where T : class {

        public FixedSelector(T behavior) {
            SelectedBehavior = behavior;
            Behaviors = new AsyncObservableCollection<T>(new[] { behavior });
        }

        public event EventHandler SelectedBehaviorChanged { add { } remove { } }

        public AsyncObservableCollection<T> Behaviors { get; set; }

        public T SelectedBehavior { get; set; }

        public T GetBehavior() {
            return SelectedBehavior;
        }

        public Type GetInterfaceType() {
            return typeof(T);
        }

        public void AddBehavior(object behavior) {
            throw new NotSupportedException();
        }
    }

    internal sealed class InMemoryProfileService : IProfileService {

        public event EventHandler LocaleChanged { add { } remove { } }

        public event EventHandler LocationChanged { add { } remove { } }

        public event EventHandler BeforeProfileChanging { add { } remove { } }

        public event EventHandler ProfileChanged { add { } remove { } }

        public event EventHandler HorizonChanged { add { } remove { } }

        public bool ProfileWasSpecifiedFromCommandLineArgs => false;

        public AsyncObservableCollection<ProfileMeta> Profiles { get; } = new();

        public IProfile ActiveProfile { get; } = new NINA.Profile.Profile("Image pipeline probe");

        public void Add() {
            throw new NotSupportedException();
        }

        public bool Clone(ProfileMeta profileInfos) {
            throw new NotSupportedException();
        }

        public bool RemoveProfile(ProfileMeta profileInfo) {
            throw new NotSupportedException();
        }

        public bool SelectProfile(ProfileMeta profileInfo) {
            throw new NotSupportedException();
        }

        public void ChangeElevation(double elevation) {
            throw new NotSupportedException();
        }

        public void ChangeHorizon(string horizonFilePath) {
            throw new NotSupportedException();
        }

        public void ChangeLatitude(double latitude) {
            throw new NotSupportedException();
        }

        public void ChangeLocale(CultureInfo language) {
            throw new NotSupportedException();
        }

        public void ChangeLongitude(double longitude) {
            throw new NotSupportedException();
        }

        public void Release() {
        }
    }
}
