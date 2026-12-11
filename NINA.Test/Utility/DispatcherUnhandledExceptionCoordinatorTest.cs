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
using NINA.Utility;
using NUnit.Framework;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace NINA.Test.Utility {

    [TestFixture]
    public class DispatcherUnhandledExceptionCoordinatorTest {

        [Test]
        public async Task Handle_ReturnsImmediatelyWhilePromptIsWaitingAndRecoversOnYes() {
            using var promptStarted = new ManualResetEventSlim(false);
            using var releasePrompt = new ManualResetEventSlim(false);
            int promptCount = 0;
            int shutdownCount = 0;
            var messages = new ConcurrentQueue<string>();
            var exceptions = new ConcurrentQueue<Exception>();

            var sut = new DispatcherUnhandledExceptionCoordinator(
                promptUser: () => {
                    Interlocked.Increment(ref promptCount);
                    promptStarted.Set();
                    releasePrompt.Wait(TimeSpan.FromSeconds(5));
                    return MessageBoxResult.Yes;
                },
                shutdownApplication: () => Interlocked.Increment(ref shutdownCount),
                logErrorMessage: messages.Enqueue,
                logException: exceptions.Enqueue);

            bool handled = sut.Handle(new NullReferenceException("AdornerLayer boom"), canPrompt: true);

            handled.Should().BeTrue();
            promptStarted.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
            sut.ActivePromptTask.IsCompleted.Should().BeFalse();

            releasePrompt.Set();
            await sut.ActivePromptTask.WaitAsync(TimeSpan.FromSeconds(5));

            promptCount.Should().Be(1);
            shutdownCount.Should().Be(0);
            exceptions.Should().HaveCount(1);
        }

        [Test]
        public async Task Handle_WhilePromptOpen_SuppressesDuplicatePromptsAndLogsSummaryOnClose() {
            using var promptStarted = new ManualResetEventSlim(false);
            using var releasePrompt = new ManualResetEventSlim(false);
            int promptCount = 0;
            var messages = new ConcurrentQueue<string>();
            var exceptions = new ConcurrentQueue<Exception>();

            var sut = new DispatcherUnhandledExceptionCoordinator(
                promptUser: () => {
                    int current = Interlocked.Increment(ref promptCount);
                    if (current == 1) {
                        promptStarted.Set();
                        releasePrompt.Wait(TimeSpan.FromSeconds(5));
                    }

                    return MessageBoxResult.Yes;
                },
                shutdownApplication: () => { },
                logErrorMessage: messages.Enqueue,
                logException: exceptions.Enqueue);

            Exception first = CreateStubbedException("Object reference not set", "at AdornerLayer.ArrangeOverride()");
            Exception dup1 = CreateStubbedException("Object reference not set", "at AdornerLayer.ArrangeOverride()");
            Exception dup2 = CreateStubbedException("Object reference not set", "at AdornerLayer.ArrangeOverride()");

            sut.Handle(first, canPrompt: true).Should().BeTrue();
            promptStarted.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();

            sut.Handle(dup1, canPrompt: true).Should().BeTrue();
            sut.Handle(dup2, canPrompt: true).Should().BeTrue();

            promptCount.Should().Be(1);
            exceptions.Should().HaveCount(1);

            releasePrompt.Set();
            await sut.ActivePromptTask.WaitAsync(TimeSpan.FromSeconds(5));

            messages.Should().Contain(m => m.Contains("Suppressed 2 repeated unhandled exception(s)"));

            // After answering Yes, a subsequent exception can open a new prompt.
            sut.Handle(CreateStubbedException("Later failure", "at Other.Method()"), canPrompt: true).Should().BeTrue();
            await sut.ActivePromptTask.WaitAsync(TimeSpan.FromSeconds(5));

            promptCount.Should().Be(2);
            exceptions.Should().HaveCount(2);
        }

        [Test]
        public async Task Handle_WhenPromptAnswersNo_InvokesShutdownAndPreventsAdditionalPrompts() {
            int promptCount = 0;
            int shutdownCount = 0;
            var messages = new ConcurrentQueue<string>();
            var exceptions = new ConcurrentQueue<Exception>();

            var sut = new DispatcherUnhandledExceptionCoordinator(
                promptUser: () => {
                    Interlocked.Increment(ref promptCount);
                    return MessageBoxResult.No;
                },
                shutdownApplication: () => Interlocked.Increment(ref shutdownCount),
                logErrorMessage: messages.Enqueue,
                logException: exceptions.Enqueue);

            sut.Handle(new InvalidOperationException("Fatal UI error"), canPrompt: true).Should().BeTrue();
            await sut.ActivePromptTask.WaitAsync(TimeSpan.FromSeconds(5));

            shutdownCount.Should().Be(1);
            promptCount.Should().Be(1);

            sut.Handle(new NullReferenceException("During shutdown"), canPrompt: true).Should().BeTrue();
            promptCount.Should().Be(1);
            shutdownCount.Should().Be(1);
        }

        [Test]
        public async Task Handle_WhenDifferentExceptionOccursWhilePromptOpen_LogsItWithoutSecondPrompt() {
            using var promptStarted = new ManualResetEventSlim(false);
            using var releasePrompt = new ManualResetEventSlim(false);
            int promptCount = 0;
            var messages = new ConcurrentQueue<string>();
            var exceptions = new ConcurrentQueue<Exception>();

            var sut = new DispatcherUnhandledExceptionCoordinator(
                promptUser: () => {
                    Interlocked.Increment(ref promptCount);
                    promptStarted.Set();
                    releasePrompt.Wait(TimeSpan.FromSeconds(5));
                    return MessageBoxResult.Yes;
                },
                shutdownApplication: () => { },
                logErrorMessage: messages.Enqueue,
                logException: exceptions.Enqueue);

            sut.Handle(CreateStubbedException("First", "at A()"), canPrompt: true).Should().BeTrue();
            promptStarted.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();

            sut.Handle(CreateStubbedException("First", "at A()"), canPrompt: true).Should().BeTrue();
            sut.Handle(CreateStubbedException("Second", "at B()"), canPrompt: true).Should().BeTrue();

            releasePrompt.Set();
            await sut.ActivePromptTask.WaitAsync(TimeSpan.FromSeconds(5));

            promptCount.Should().Be(1);
            exceptions.Should().HaveCount(2);
            messages.Should().Contain(m => m.Contains("Suppressed 1 repeated unhandled exception(s)"));
        }

        [Test]
        public void Handle_StylusRefreshTabletsBug_AutoRecoversWithoutPrompt() {
            int promptCount = 0;
            var messages = new ConcurrentQueue<string>();
            var exceptions = new ConcurrentQueue<Exception>();

            var sut = new DispatcherUnhandledExceptionCoordinator(
                promptUser: () => {
                    Interlocked.Increment(ref promptCount);
                    return MessageBoxResult.No;
                },
                shutdownApplication: () => { },
                logErrorMessage: messages.Enqueue,
                logException: exceptions.Enqueue);

            var stylusException = new StubbedInvalidOperationException(
                "Collection was modified",
                "   at System.Windows.Input.StylusWisp.WispLogic.RefreshTablets()");

            bool handled = sut.Handle(stylusException, canPrompt: true);

            handled.Should().BeTrue();
            promptCount.Should().Be(0);
            messages.Any(m => m.Contains("WPF Stylus bug")).Should().BeTrue();
        }

        [Test]
        public async Task Handle_InvalidOperationExceptionWithNullStackTrace_DoesNotThrowAndOpensPrompt() {
            int promptCount = 0;
            var messages = new ConcurrentQueue<string>();
            var exceptions = new ConcurrentQueue<Exception>();

            var sut = new DispatcherUnhandledExceptionCoordinator(
                promptUser: () => {
                    Interlocked.Increment(ref promptCount);
                    return MessageBoxResult.Yes;
                },
                shutdownApplication: () => { },
                logErrorMessage: messages.Enqueue,
                logException: exceptions.Enqueue);

            var exceptionWithoutStackTrace = new InvalidOperationException("No stack trace");

            bool handled = sut.Handle(exceptionWithoutStackTrace, canPrompt: true);
            await sut.ActivePromptTask.WaitAsync(TimeSpan.FromSeconds(5));

            handled.Should().BeTrue();
            promptCount.Should().Be(1);
        }

        [Test]
        public void Handle_WhenCanPromptIsFalse_LogsAndReturnsFalse() {
            int promptCount = 0;
            var messages = new ConcurrentQueue<string>();
            var exceptions = new ConcurrentQueue<Exception>();

            var sut = new DispatcherUnhandledExceptionCoordinator(
                promptUser: () => {
                    Interlocked.Increment(ref promptCount);
                    return MessageBoxResult.No;
                },
                shutdownApplication: () => { },
                logErrorMessage: messages.Enqueue,
                logException: exceptions.Enqueue);

            bool handled = sut.Handle(new Exception("No app"), canPrompt: false);

            handled.Should().BeFalse();
            promptCount.Should().Be(0);
            exceptions.Should().HaveCount(1);
        }

        private static Exception CreateStubbedException(string message, string stackTrace) {
            return new StubbedNullReferenceException(message, stackTrace);
        }

        private sealed class StubbedNullReferenceException : NullReferenceException {
            private readonly string stackTrace;

            public StubbedNullReferenceException(string message, string stackTrace) : base(message) {
                this.stackTrace = stackTrace;
            }

            public override string StackTrace => stackTrace;
        }

        private sealed class StubbedInvalidOperationException : InvalidOperationException {
            private readonly string stackTrace;

            public StubbedInvalidOperationException(string message, string stackTrace) : base(message) {
                this.stackTrace = stackTrace;
            }

            public override string StackTrace => stackTrace;
        }
    }
}
