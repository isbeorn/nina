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
using NINA.Profile.Interfaces;
using NINA.Sequencer;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.Editing;
using NINA.Sequencer.Logic;
using Expression = NINA.Sequencer.Logic.Expression;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.SequenceItem.Expressions;
using NINA.Sequencer.Serialization;
using NINA.Sequencer.Trigger;
using NINA.Sequencer.Utility.DateTimeProvider;
using NUnit.Framework;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using static NINA.Test.Sequencer.Editing.CoreEditorTestScope;

namespace NINA.Test.Sequencer.Editing {
    [TestFixture, Apartment(ApartmentState.STA), NonParallelizable]
    public class SequencerLifetimeTest {
        [TestCase(typeof(NINA.Sequencer.Trigger.Platesolving.CenterAfterDriftTrigger), false)]
        [TestCase(typeof(NINA.Sequencer.Trigger.Platesolving.CenterAfterDriftTrigger), true)]
        [TestCase(typeof(NINA.Sequencer.Trigger.SafetyMonitor.TriggerOnUnsafe), false)]
        [TestCase(typeof(NINA.Sequencer.Trigger.SafetyMonitor.TriggerOnUnsafe), true)]
        [TestCase(typeof(NINA.Sequencer.Trigger.Connect.ReconnectOnDownloadFailure), false)]
        [TestCase(typeof(NINA.Sequencer.Trigger.Connect.ReconnectOnDownloadFailure), true)]
        public void RemovedActiveTriggerAncestor_IsCollected(Type type, bool stillRunning) {
            using var scope = new CoreEditorTestScope(initializeEditor: false);
            var references = InitializeAndRemoveTriggerAncestor(scope, type, stillRunning);
            try {
                AssertCollected(references, scope.ClearServiceInvocations);
            } finally {
                if (references[1].Item2.Target is ISequenceTrigger trigger) {
                    trigger.SequenceBlockTeardown();
                    trigger.SequenceBlockTeardown();
                }
            }
            GC.KeepAlive(scope);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (string, WeakReference)[] InitializeAndRemoveTriggerAncestor(CoreEditorTestScope scope, Type type, bool stillRunning) {
            var ancestor = new SequentialContainer();
            var parent = new SequentialContainer();
            var trigger = (ISequenceTrigger)scope.Create(type);
            ancestor.Add(parent);
            scope.Root.Add(ancestor);
            parent.Status = NINA.Core.Enum.SequenceEntityStatus.RUNNING;
            parent.Add(trigger);
            trigger.SequenceBlockInitialize();
            if (!stillRunning) parent.Status = NINA.Core.Enum.SequenceEntityStatus.FINISHED;
            ancestor.Detach();
            // Repeated ancestor notifications must not reactivate a detached subtree.
            ancestor.AfterParentChanged();
            scope.History.Clear();
            scope.ClearServiceInvocations();
            return new[] { ("removed ancestor", new WeakReference(ancestor)), ("active trigger", new WeakReference(trigger)) };
        }

        // Roots are replaced, not deleted as child entities.
        private static IEnumerable<Type> CoreEntities => CoreEditorHistoryTest.CoreEntities.Where(type => type != typeof(SequenceRootContainer));

        // One collection checks all entities, as each collection takes longer than creating an entity. A survivor is reported with its type.
        private static (string, WeakReference)[] ForEveryEntity(Func<Type, IEnumerable<(string Name, WeakReference Reference)>> create) {
            return CoreEntities
                .SelectMany(type => create(type).Select(entry => ($"{entry.Name} of {type.Name}", entry.Reference)))
                .ToArray();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RemovedEntities_AreCollected(bool showView) {
            using var scope = new CoreEditorTestScope(initializeEditor: showView);
            var references = ForEveryEntity(type => CreateAndRemove(scope, type, showView));

            AssertCollected(references, scope.ClearServiceInvocations);

            GC.KeepAlive(scope);
        }

        [Test]
        public void RetainedClones_DoNotRetainDeletedSources() {
            using var scope = new CoreEditorTestScope(initializeEditor: false);
            var references = ForEveryEntity(type => new[] { ("clone source", CloneAndRemoveSource(scope, type)) });
            AssertCollected(references);
            GC.KeepAlive(scope);
        }

        [Test]
        public void UnloadedEditors_AreCollectedWhileEntitiesRemainAttached() {
            using var scope = new CoreEditorTestScope();
            var references = ForEveryEntity(type => ShowAndUnloadEditor(scope, type));
            AssertCollected(references);
            GC.KeepAlive(scope);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (string, WeakReference)[] ShowAndUnloadEditor(CoreEditorTestScope scope, Type type) {
            var entity = scope.Create(type);
            scope.Show(entity);
            var view = Descendants<FrameworkElement>(scope.Host).FirstOrDefault(element => element.TemplatedParent is ContentPresenter presenter
                && ReferenceEquals(presenter.Content, entity));
            if (scope.Host.ContentTemplate != null) {
                view.Should().NotBeNull($"the compiled template for {type.Name} must produce an editor before its lifetime is checked");
            }

            scope.Host.Content = null;
            scope.Host.DataContext = null;
            scope.Host.ContentTemplate = null;
            Drain();
            scope.ClearServiceInvocations();
            return view == null ? Array.Empty<(string, WeakReference)>() : new[] { ("unloaded editor", new WeakReference(view)) };
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference CloneAndRemoveSource(CoreEditorTestScope scope, Type type) {
            var original = scope.Create(type);
            if (original is TimeCondition time) time.SelectedProvider = time.DateTimeProviders.Last();
            Add(scope, original);
            var clone = (ISequenceEntity)original.Clone();
            Add(scope, clone);
            original.DetachCommand.Execute(null);
            scope.History.Clear();
            scope.ClearServiceInvocations();
            return new WeakReference(original);
        }

        private static void Add(CoreEditorTestScope scope, ISequenceEntity entity) {
            switch (entity) {
                case ISequenceCondition condition: scope.Root.Add(condition); break;
                case ISequenceTrigger trigger: scope.Root.Add(trigger); break;
                case ISequenceItem item: scope.Root.Add(item); break;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static List<(string Name, WeakReference Reference)> CreateAndRemove(CoreEditorTestScope scope, Type type, bool showView) {
            var references = new List<(string, WeakReference)>();
            var original = scope.Create(type, useRealWatchdog: true);
            if (original is TimeCondition time) time.SelectedProvider = time.DateTimeProviders.Last();
            var clone = (ISequenceEntity)((ICloneable)original).Clone();
            foreach (var entity in new[] { original, clone }) {
                references.Add((ReferenceEquals(entity, original) ? "original" : "clone", new WeakReference(entity)));
                if (showView) {
                    scope.Show(entity);
                    var view = Descendants<FrameworkElement>(scope.Host).FirstOrDefault(element => element.TemplatedParent is ContentPresenter presenter
                        && ReferenceEquals(presenter.Content, entity));
                    if (scope.Host.ContentTemplate != null) {
                        view.Should().NotBeNull($"the compiled template for {type.Name} must produce an editor before its lifetime is checked");
                    }

                    // Instructions without settings have no editor template to retain.
                    if (view != null) references.Add(($"view {view.GetType().Name}", new WeakReference(view)));
                } else Add(scope, entity);
                entity.DetachCommand.Execute(null);
                scope.Host.Content = null;
                scope.Host.DataContext = null;
                scope.Host.ContentTemplate = null;
                Drain();
                scope.History.Clear();
            }
            // Invocation recording is a test-only owner of service arguments, unlike the services themselves.
            scope.ClearServiceInvocations();
            return references;
        }

        [TestCase(1)]
        [TestCase(100)]
        public void RepeatedSymbolGraphRemoval_ReleasesConsumersAndStaticCacheEntries(int cycles) {
            using var scope = new CoreEditorTestScope(initializeEditor: false);
            scope.History.IsEnabled = false;
            var global = new GlobalConstant();
            global.Expr = new Expression("10", global);
            scope.Root.Add(global);
            global.Identifier = "gc_audit_global";
            int cachedScopes = UserSymbol.SymbolCache.Count;
            var references = new List<(string, WeakReference)>();
            for (int i = 0; i < cycles; i++) references.AddRange(CreateAndRemoveSymbolGraph(scope, global));

            global.Consumers.Should().BeEmpty();
            AssertCollected(references);
            UserSymbol.SymbolCache.Count.Should().Be(cachedScopes);
            TestContext.Progress.WriteLine($"Symbol graph churn: {cycles} cycles, {references.Count} objects, 0 survivors.");
            GC.KeepAlive(scope);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (string, WeakReference)[] CreateAndRemoveSymbolGraph(CoreEditorTestScope scope, GlobalConstant global) {
            var graph = new SequentialContainer();
            scope.Root.Add(graph);
            var local = new Variable();
            local.Expr = new Expression("2", local);
            local.OriginalExpr = new Expression("2", local);
            graph.Add(local);
            local.Identifier = "gc_audit_local";
            var condition = new LoopCondition();
            graph.Add(condition);
            condition.IterationsExpression = new Expression("gc_audit_global + gc_audit_local", condition) { SymbolBroker = Mock.Of<ISymbolBroker>() };
            condition.IterationsExpression.Evaluate(ignoreRoot: true);
            global.Consumers.Should().ContainKey(condition.IterationsExpression);
            local.Consumers.Should().ContainKey(condition.IterationsExpression);
            graph.DetachCommand.Execute(null);
            scope.ClearServiceInvocations();
            return new[] { ("graph", new WeakReference(graph)), ("local symbol", new WeakReference(local)),
                ("condition", new WeakReference(condition)), ("expression", new WeakReference(condition.IterationsExpression)) };
        }

        [Test]
        public void SavedCopy_IsCollectedWhileItsSymbolStaysInTheSequence() {
            using var scope = new CoreEditorTestScope(initializeEditor: false);
            var global = AddGlobal(scope);
            var copy = SaveAndDropCopy(scope);
            AssertCollected(new[] { ("saved copy", copy) });
            global.Consumers.Should().ContainSingle("only the block of the sequence uses the symbol");
            GC.KeepAlive(scope);
        }

        [Test]
        public void SavedCopy_FollowsSymbolAfterItIsAddedToTheSequence() {
            using var scope = new CoreEditorTestScope(initializeEditor: false);
            var global = AddGlobal(scope);
            var copy = (SequentialContainer)SaveCopy(scope);
            var wait = (NINA.Sequencer.SequenceItem.Utility.WaitForTimeSpan)copy.Items.Single();
            wait.TimeExpression.Value.Should().Be(11);

            scope.Root.Add(copy);
            global.Expr.Definition = "20";

            global.Consumers.Should().ContainKey(wait.TimeExpression);
            wait.TimeExpression.Value.Should().Be(21);
        }

        [Test]
        public void DetachedContainer_ReleasesOnlyTheSymbolsOfTheSequence() {
            using var scope = new CoreEditorTestScope(initializeEditor: false);
            var global = AddGlobal(scope);
            var detached = new SequentialContainer();
            var local = new Constant();
            local.Expr = new Expression("2", local);
            detached.Add(local);
            local.Identifier = "gc_detached_local";
            var condition = new LoopCondition();
            detached.Add(condition);
            var expression = new Expression("gc_saved_global + gc_detached_local", condition) { SymbolBroker = Mock.Of<ISymbolBroker>() };
            condition.IterationsExpression = expression;

            expression.Evaluate(ignoreRoot: true);

            expression.Value.Should().Be(12);
            global.Consumers.Should().BeEmpty();
            local.Consumers.Should().ContainKey(expression);
            expression.Resolved.Should().ContainSingle().Which.Key.Should().Be("gc_detached_local");

            global.Expr.Definition = "20";
            expression.Evaluate(ignoreRoot: true);

            expression.Value.Should().Be(22);
        }

        private static GlobalConstant AddGlobal(CoreEditorTestScope scope) {
            var global = new GlobalConstant();
            global.Expr = new Expression("10", global);
            scope.Root.Add(global);
            global.Identifier = "gc_saved_global";
            return global;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference SaveAndDropCopy(CoreEditorTestScope scope) {
            return new WeakReference(SaveCopy(scope));
        }

        private static ISequenceContainer SaveCopy(CoreEditorTestScope scope) {
            var block = new SequentialContainer();
            block.Add(new NINA.Sequencer.SequenceItem.Utility.WaitForTimeSpan());
            scope.Root.Add(block);
            ((NINA.Sequencer.SequenceItem.Utility.WaitForTimeSpan)block.Items[0]).TimeExpression.Definition = "gc_saved_global + 1";
            var copy = (ISequenceContainer)block.Clone();
            copy.AttachNewParent(null);
            new SequenceJsonConverter(Mock.Of<ISequencerFactory>(f => f.DateTimeProviders == new List<IDateTimeProvider>())).Serialize(copy).Should().Contain("\"Time\": 11");
            return copy;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ClosedTemplateSession_IsCollected(bool delete) {
            using var scope = new CoreEditorTestScope(initializeEditor: false);
            var references = OpenAndCloseTemplateSession(scope, delete);
            AssertCollected(references);
            GC.KeepAlive(scope);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (string, WeakReference)[] OpenAndCloseTemplateSession(CoreEditorTestScope scope, bool delete) {
            var template = new SequentialContainer();
            template.Add(new NINA.Sequencer.SequenceItem.Utility.WaitForTimeSpan());
            var resolver = new TemplateLinkResolver();
            var saved = new TemplatedSequenceContainer((IProfileService)Application.Current.Resources["ProfileService"], "Test", template,
                new TemplateReference { SourceKind = TemplateReferenceSourceKind.User, RelativePath = "lifetime.template.json", DisplayName = "Lifetime" }, resolver);
            resolver.UpdateTemplates(new[] { saved }, true, null);
            var linked = new LinkedTemplateContainer(resolver);
            linked.MaterializeFromTemplate(saved, true);
            scope.Root.Add(linked);
            linked.BeginEditTemplateCommand.Execute(null);
            linked.IsEditing.Should().BeTrue();
            var session = scope.History.ForContents(linked);
            session.Should().NotBeSameAs(scope.History);
            var contents = (SequenceContainer)linked.Items.Single();
            contents.DisableEnableCommand.Execute(null);
            session.Position.Should().Be(1);
            if (delete) linked.DetachCommand.Execute(null);
            else linked.CancelEditTemplateCommand.Execute(null);
            scope.History.Clear();
            scope.ClearServiceInvocations();
            return new[] { ("template session", new WeakReference(session)), ("edited contents", new WeakReference(contents)) };
        }

        [Test]
        public void ReplacedTemplateContents_AreCollected() {
            using var scope = new CoreEditorTestScope(initializeEditor: false);
            int cachedScopes = UserSymbol.SymbolCache.Count;
            var references = ReplaceTemplateContents(scope);
            AssertCollected(references);
            UserSymbol.SymbolCache.Count.Should().Be(cachedScopes + 2, "only the current contents define symbols");
            GC.KeepAlive(scope);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (string, WeakReference)[] ReplaceTemplateContents(CoreEditorTestScope scope) {
            var template = new SequentialContainer();
            template.Add(new Constant { Identifier = "gc_template_local" });
            template.Add(new GlobalConstant { Identifier = "gc_template_global" });
            var reference = new TemplateReference { SourceKind = TemplateReferenceSourceKind.User, RelativePath = "replaced.template.json", DisplayName = "Replaced" };
            var resolver = new TemplateLinkResolver();
            var profileService = (IProfileService)Application.Current.Resources["ProfileService"];
            resolver.UpdateTemplates(new[] { new TemplatedSequenceContainer(profileService, "Test", template, reference, resolver) }, true, null);
            var linked = new LinkedTemplateContainer(resolver) { TemplateReference = reference.Clone() };
            scope.Root.Add(linked);
            linked.TryResolveTemplate().Should().BeTrue();
            var contents = linked.Items.Single();
            linked.TryResolveTemplate().Should().BeTrue();
            linked.Items.Single().Should().NotBeSameAs(contents);
            ((ISequenceContainer)linked.Items.Single()).Items.OfType<UserSymbol>().Select(symbol => symbol.Identifier)
                .Should().Equal("gc_template_local", "gc_template_global");
            return new[] { ("replaced contents", new WeakReference(contents)) };
        }

        [TestCase("item")]
        [TestCase("condition")]
        [TestCase("trigger")]
        public void ReplacedRoot_ReleasesAllChildKinds(string childKind) {
            using var scope = new CoreEditorTestScope(initializeEditor: false);
            var removed = ReplaceRoot(scope, childKind);
            try {
                AssertCollected(removed.References);
                GC.KeepAlive(removed.Sequencer);
                GC.KeepAlive(scope);
            } finally {
                // A failing watchdog-lifetime assertion must not leave a background task running.
                CleanupRoot(removed.References[0].Reference);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (NINA.Sequencer.Sequencer Sequencer, (string Name, WeakReference Reference)[] References) ReplaceRoot(CoreEditorTestScope scope, string childKind) {
            var root = new SequenceRootContainer();
            var condition = (MoonAltitudeCondition)scope.Create(typeof(MoonAltitudeCondition), useRealWatchdog: true);
            if (childKind == "condition") root.Add(condition);
            else if (childKind == "item") {
                var container = new SequentialContainer();
                root.Add(container);
                container.Add(condition);
            } else {
                var trigger = (NINA.Sequencer.Trigger.Utility.CustomTrigger)scope.Create(typeof(NINA.Sequencer.Trigger.Utility.CustomTrigger));
                root.Add(trigger);
                trigger.TriggerRunner.Add(condition);
            }
            condition.ConditionWatchdog.WatchdogTask.Should().NotBeNull();
            var sequencer = new NINA.Sequencer.Sequencer(root);
            var watchdog = condition.ConditionWatchdog.WatchdogTask;
            sequencer.MainContainer = root;
            condition.ConditionWatchdog.WatchdogTask.Should().BeSameAs(watchdog, "assigning the same root must preserve its attachment");
            sequencer.MainContainer = new SequenceRootContainer();
            scope.ClearServiceInvocations();
            return (sequencer, new[] { ("old root", new WeakReference(root)), ("watchdog condition", new WeakReference(condition)) });
        }

        [Test]
        public void ClearSequence_ReleasesRemovedGraphViewsAndTemplateHistoryWhileEditorRemainsAlive() {
            using var scope = new CoreEditorTestScope();
            var references = ClearSequenceWithOpenEditors(scope);

            AssertCollected(references, scope.ClearServiceInvocations);

            scope.History.Entries.Should().ContainSingle();
            scope.History.CanUndo.Should().BeFalse();
            scope.History.CanRedo.Should().BeFalse();
            scope.History.HasPendingEdit.Should().BeFalse();
            scope.Host.Content.Should().BeOfType<NINA.View.Sequencer.SequenceView>();
            GC.KeepAlive(scope);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (string, WeakReference)[] ClearSequenceWithOpenEditors(CoreEditorTestScope scope) {
            Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary {
                Source = new Uri("/NINA.WPF.Base;component/Resources/Styles/Path.xaml", UriKind.Relative)
            });
            var area = new TargetAreaContainer();
            scope.Root.Add(new StartAreaContainer());
            scope.Root.Add(area);
            scope.Root.Add(new EndAreaContainer());
            var group = new SequentialContainer { Name = "Removed group", IsExpanded = true };
            var exposure = (NINA.Sequencer.SequenceItem.Imaging.TakeExposure)scope.Create(typeof(NINA.Sequencer.SequenceItem.Imaging.TakeExposure));
            group.Add(exposure);
            area.Add(group);
            var deleted = new NINA.Sequencer.SequenceItem.Utility.WaitForTimeSpan();
            area.Add(deleted);
            deleted.DetachCommand.Execute(null);
            scope.History.Position.Should().Be(1);

            var template = new SequentialContainer();
            template.Add(new NINA.Sequencer.SequenceItem.Utility.WaitForTimeSpan());
            var resolver = new TemplateLinkResolver();
            var saved = new TemplatedSequenceContainer((IProfileService)Application.Current.Resources["ProfileService"], "Test", template,
                new TemplateReference { SourceKind = TemplateReferenceSourceKind.User, RelativePath = "clear-lifetime.template.json", DisplayName = "Clear lifetime" }, resolver);
            resolver.UpdateTemplates(new[] { saved }, true, null);
            var linked = new LinkedTemplateContainer(resolver);
            linked.MaterializeFromTemplate(saved, true);
            area.Add(linked);
            linked.BeginEditTemplateCommand.Execute(null);
            linked.IsEditing.Should().BeTrue();
            var session = scope.History.ForContents(linked);
            var contents = (SequenceContainer)linked.Items.Single();
            contents.DisableEnableCommand.Execute(null);
            session.Position.Should().Be(1);

            var view = new NINA.View.Sequencer.SequenceView {
                DataContext = new { Sequencer = new { Items = new[] { scope.Root } }, IsLocked = false, CanDragAndDrop = true }
            };
            scope.Host.Content = view;
            view.UpdateLayout();
            Drain();
            exposure.ShowMenu = true;
            view.UpdateLayout();
            Drain();
            var block = Descendants<NINA.View.Sequencer.SequenceBlockView>(view).Single(element => ReferenceEquals(element.DataContext, exposure));
            var attempts = Descendants<TextBox>(block).Single(box =>
                box.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == nameof(exposure.Attempts));
            attempts.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice,
                new TextComposition(InputManager.Current, attempts, "3")) { RoutedEvent = TextCompositionManager.PreviewTextInputEvent });
            attempts.SetCurrentValue(TextBox.TextProperty, "3");
            scope.History.HasPendingEdit.Should().BeTrue();
            scope.History.ForContents(linked).Should().BeSameAs(session);
            Descendants<TabItem>(view).Single(tab => tab.Name == "EditHistoryTab").IsSelected = true;
            view.UpdateLayout();
            Drain();
            var historyView = Descendants<NINA.View.Sequencer.SequenceEditHistoryView>(view).Single();
            historyView.DataContext.Should().BeSameAs(session);

            scope.Window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => {
                var dialog = Application.Current.Windows.OfType<NINA.Core.MyMessageBox.MyMessageBoxView>().FirstOrDefault();
                if (dialog != null) dialog.DialogResult = true;
            }));
            scope.Root.DetachCommand.Execute(null);
            view.UpdateLayout();
            Drain();
            area.Items.Should().BeEmpty();
            exposure.Attempts.Should().Be(3, "Clear flushes the pending input before releasing its editor");
            scope.History.ActiveHistory.Should().BeSameAs(scope.History);
            historyView.DataContext.Should().BeSameAs(scope.History, "the visible sidebar must release its old template session");
            scope.ClearServiceInvocations();
            return new[] { ("removed group", new WeakReference(group)), ("removed exposure", new WeakReference(exposure)),
                ("removed editor", new WeakReference(block)), ("pending editor", new WeakReference(attempts)),
                ("previous history item", new WeakReference(deleted)), ("template", new WeakReference(linked)),
                ("template contents", new WeakReference(contents)), ("template history", new WeakReference(session)) };
        }

        [Test]
        public void DiscardedRedoBranch_ReleasesUndoneClone() {
            using var scope = new CoreEditorTestScope(initializeEditor: false);
            var clone = AddCloneAndDiscardRedo(scope);
            AssertCollected(new[] { ("undone clone", clone) });
            GC.KeepAlive(scope);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference AddCloneAndDiscardRedo(CoreEditorTestScope scope) {
            var original = new NINA.Sequencer.SequenceItem.Utility.WaitForTimeSpan();
            scope.Root.Add(original);
            original.AddCloneToParentCommand.Execute(null);
            var clone = scope.Root.Items.Last();
            clone.Should().NotBeSameAs(original);
            scope.History.Undo().Should().BeTrue();
            original.DisableEnableCommand.Execute(null);
            scope.History.CanRedo.Should().BeFalse();
            return new WeakReference(clone);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CleanupRoot(WeakReference reference) {
            if (reference.Target is not SequenceRootContainer root) return;
            foreach (var item in root.GetItemsSnapshot()) item.Detach();
            foreach (var condition in root.GetConditionsSnapshot()) condition.Detach();
            foreach (var trigger in root.GetTriggersSnapshot()) trigger.Detach();
        }

        internal static void AssertCollected(IEnumerable<(string Name, WeakReference Reference)> references, Action? clearInvocations = null) {
            var timeout = Stopwatch.StartNew();
            string[] survivors;
            do {
                Drain();
                clearInvocations?.Invoke();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Drain();
                GC.Collect();
                survivors = references.Where(reference => reference.Reference.IsAlive).Select(reference => reference.Name).ToArray();
                if (survivors.Length == 0) break;
                // Allow cancelled watchdogs and queued WPF cleanup to complete.
                Thread.Sleep(10);
            } while (timeout.Elapsed < TimeSpan.FromSeconds(2));
            survivors.Should().BeEmpty("detached entities and views must be collectible while the editor and services stay alive");
        }
    }
}