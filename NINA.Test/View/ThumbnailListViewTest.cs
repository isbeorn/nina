#region "copyright"

/*
    Copyright (c) 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using Moq;
using NINA.Core.Utility;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Image;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.View;
using NINA.ViewModel;
using NINA.WPF.Base.Interfaces.Mediator;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace NINA.Test.View {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class ThumbnailListViewTest {
        private PluginViewResources resources = null!;
        private ThumbnailVM sut = null!;

        [SetUp]
        public void SetUp() {
            resources = new PluginViewResources();
            sut = new ThumbnailVM(Mock.Of<IProfileService>(), Mock.Of<IImagingMediator>(), Mock.Of<IImageSaveMediator>(), Mock.Of<IImageDataFactory>());
        }

        [TearDown]
        public void TearDown() {
            resources.Dispose();
        }

        [Test]
        public void NewThumbnail_KeepsTheListItemsOfTheOthers() {
            var view = new ThumbnailListView { DataContext = sut };
            var window = new Window {
                Width = 400,
                Height = 300,
                Left = -32000,
                Top = -32000,
                ShowActivated = false,
                ShowInTaskbar = false,
                Content = view
            };

            try {
                window.Show();
                for (int i = 0; i < 50; i++) {
                    Add();
                }

                Drain();
                var items = sut.Thumbnails.ToDictionary(thumbnail => thumbnail, ListItem);
                items.Values.Should().NotContainNulls();

                Thumbnail oldest = sut.Thumbnails.First().Value;
                Thumbnail newest = Add();
                Drain();

                view.ListBox.Items.Cast<Thumbnail>().Should().Equal(sut.Thumbnails).And.HaveCount(50);
                view.ListBox.SelectedItem.Should().BeSameAs(newest);
                sut.Thumbnails.Where(thumbnail => thumbnail.IsSelected).Should().Equal(newest);
                foreach (var (thumbnail, item) in items.Where(entry => entry.Key != oldest)) {
                    ListItem(thumbnail).Should().BeSameAs(item);
                }
            } finally {
                window.Close();
            }

            ListBoxItem ListItem(Thumbnail thumbnail) => (ListBoxItem)view.ListBox.ItemContainerGenerator.ContainerFromItem(thumbnail);
        }

        [Test]
        public void Thumbnails_KeepReportingOneResetPerChange() {
            var changes = new List<NotifyCollectionChangedAction>();
            var itemChanges = new List<NotifyCollectionChangedAction>();
            sut.Thumbnails.CollectionChanged += (_, e) => changes.Add(e.Action);
            sut.ThumbnailItems.CollectionChanged += (_, e) => itemChanges.Add(e.Action);

            for (int i = 0; i < 52; i++) {
                Add();
                sut.ThumbnailItems.Should().Equal(sut.Thumbnails);
            }

            changes.Should().HaveCount(52).And.OnlyContain(action => action == NotifyCollectionChangedAction.Reset);
            itemChanges.Count(action => action == NotifyCollectionChangedAction.Add).Should().Be(52);
            itemChanges.Count(action => action == NotifyCollectionChangedAction.Remove).Should().Be(2);
            itemChanges.Should().HaveCount(54);
        }

        [Test]
        public void ThumbnailItems_FollowRemovedClearedAndReplacedThumbnails() {
            for (int i = 0; i < 5; i++) {
                Add();
            }

            // Remove raises no event, so it is visible with the next change.
            sut.Thumbnails.Remove(sut.Thumbnails.ElementAt(2));
            Add();
            sut.ThumbnailItems.Should().Equal(sut.Thumbnails).And.HaveCount(5);

            sut.Thumbnails.Clear();
            sut.ThumbnailItems.Should().BeEmpty();

            Add();
            var replaced = sut.Thumbnails;
#pragma warning disable CS0612 // The obsolete list type is part of IThumbnailVM
            sut.Thumbnails = new ObservableLimitedSizedStack<Thumbnail>(2, [NewThumbnail(), NewThumbnail()]);
#pragma warning restore CS0612
            sut.ThumbnailItems.Should().Equal(sut.Thumbnails).And.HaveCount(2);

            replaced.Add(NewThumbnail());
            Add();
            sut.ThumbnailItems.Should().Equal(sut.Thumbnails).And.HaveCount(2);

            sut.Thumbnails = null!;
            sut.ThumbnailItems.Should().BeEmpty();
        }

        [Test]
        public void ThumbnailItems_ChangeOnTheDispatcherOnly() {
            var threads = new HashSet<int>();
            sut.ThumbnailItems.CollectionChanged += (_, _) => threads.Add(Environment.CurrentManagedThreadId);

            Task.Run(() => {
                for (int i = 0; i < 60; i++) {
                    sut.Thumbnails.Add(NewThumbnail());
                }
            }).Wait();
            Add();
            sut.ThumbnailItems.Should().Equal(sut.Thumbnails).And.HaveCount(50);

            Drain();
            sut.ThumbnailItems.Should().Equal(sut.Thumbnails).And.HaveCount(50);
            threads.Should().Equal(Environment.CurrentManagedThreadId);
        }

        private Thumbnail Add() {
            Thumbnail thumbnail = NewThumbnail();
            sut.Thumbnails.Add(thumbnail);
            sut.SelectedThumbnail = thumbnail;
            return thumbnail;
        }

        private static Thumbnail NewThumbnail() => new(Mock.Of<IImageDataFactory>()) { ImagePath = new Uri("C:/image.fits") };

        private static void Drain() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }
}
