#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;

namespace NINA.Utility {

    internal sealed class DispatcherUnhandledExceptionCoordinator {
        private const string StylusRefreshTabletsFrame = "System.Windows.Input.StylusWisp.WispLogic.RefreshTablets";

        private readonly object syncLock = new object();
        private readonly Func<MessageBoxResult> promptUser;
        private readonly Action shutdownApplication;
        private readonly Action<string> logErrorMessage;
        private readonly Action<Exception> logException;
        private readonly Action<XamlParseException> logXamlResources;

        private bool isPromptOpen;
        private bool isShuttingDown;
        private ExceptionSignature activeSignature;
        private int suppressedDuplicateCount;
        private Task activePromptTask = Task.CompletedTask;

        public DispatcherUnhandledExceptionCoordinator(
            Func<MessageBoxResult> promptUser,
            Action shutdownApplication,
            Action<string> logErrorMessage,
            Action<Exception> logException,
            Action<XamlParseException> logXamlResources = null) {
            this.promptUser = promptUser ?? throw new ArgumentNullException(nameof(promptUser));
            this.shutdownApplication = shutdownApplication ?? throw new ArgumentNullException(nameof(shutdownApplication));
            this.logErrorMessage = logErrorMessage ?? throw new ArgumentNullException(nameof(logErrorMessage));
            this.logException = logException ?? throw new ArgumentNullException(nameof(logException));
            this.logXamlResources = logXamlResources;
        }

        internal Task ActivePromptTask {
            get {
                lock (syncLock) {
                    return activePromptTask;
                }
            }
        }

        public bool Handle(Exception exception, bool canPrompt) {
            if (exception == null) {
                return false;
            }

            if (IsStylusRefreshTabletsBug(exception)) {
                lock (syncLock) {
                    LogUnhandledExceptionLocked(exception);
                    logErrorMessage("The exception is related to the WPF Stylus bug and therefore tries to recover automatically");
                }

                return true;
            }

            bool shouldStartPrompt = false;

            lock (syncLock) {
                ExceptionSignature signature = ExceptionSignature.From(exception);

                if ((isPromptOpen || isShuttingDown) && signature.Equals(activeSignature)) {
                    suppressedDuplicateCount++;
                    return true;
                }

                FlushSuppressedDuplicatesLocked();
                LogUnhandledExceptionLocked(exception);

                if (exception is XamlParseException xamlEx) {
                    logXamlResources?.Invoke(xamlEx);
                }

                if (!canPrompt) {
                    return false;
                }

                if (isPromptOpen || isShuttingDown) {
                    activeSignature = signature;
                    return true;
                }

                isPromptOpen = true;
                activeSignature = signature;
                suppressedDuplicateCount = 0;
                shouldStartPrompt = true;
            }

            if (shouldStartPrompt) {
                Task promptTask = Task.Factory.StartNew(RunPrompt, TaskCreationOptions.LongRunning);

                lock (syncLock) {
                    activePromptTask = promptTask;
                }
            }

            return true;
        }

        private static bool IsStylusRefreshTabletsBug(Exception exception) {
            return exception is InvalidOperationException
                && exception.StackTrace?.Contains(StylusRefreshTabletsFrame) == true;
        }

        private void LogUnhandledExceptionLocked(Exception exception) {
            logErrorMessage($"An unhandled exception has occurred of type {exception.GetType()}");

            if (exception.InnerException != null) {
                string message =
                    $"{exception.Message}{Environment.NewLine}{exception.StackTrace}{Environment.NewLine}" +
                    $"Inner Exception of type {exception.InnerException.GetType()}: {Environment.NewLine}" +
                    $"{exception.InnerException}{exception.StackTrace}";
                logErrorMessage(message);
            } else {
                logException(exception);
            }
        }

        private void FlushSuppressedDuplicatesLocked() {
            if (suppressedDuplicateCount <= 0) {
                return;
            }

            logErrorMessage(
                $"Suppressed {suppressedDuplicateCount} repeated unhandled exception(s) of type {activeSignature.ExceptionType} while recovery prompt was active");
            suppressedDuplicateCount = 0;
        }

        private void RunPrompt() {
            MessageBoxResult result = MessageBoxResult.No;

            try {
                result = promptUser();
            } catch (Exception ex) {
                logException(ex);
            }

            bool shouldShutdown = result != MessageBoxResult.Yes;

            lock (syncLock) {
                FlushSuppressedDuplicatesLocked();
                isPromptOpen = false;

                if (shouldShutdown) {
                    isShuttingDown = true;
                } else {
                    activeSignature = default;
                }
            }

            if (shouldShutdown) {
                try {
                    shutdownApplication();
                } catch (Exception ex) {
                    logException(ex);
                }
            }
        }

        private readonly struct ExceptionSignature : IEquatable<ExceptionSignature> {
            public ExceptionSignature(Type exceptionType, string message, string stackTrace) {
                ExceptionType = exceptionType;
                Message = message;
                StackTrace = stackTrace;
            }

            public Type ExceptionType { get; }

            public string Message { get; }

            public string StackTrace { get; }

            public static ExceptionSignature From(Exception exception) {
                return new ExceptionSignature(exception.GetType(), exception.Message, exception.StackTrace);
            }

            public bool Equals(ExceptionSignature other) {
                return ExceptionType == other.ExceptionType
                    && string.Equals(Message, other.Message, StringComparison.Ordinal)
                    && string.Equals(StackTrace, other.StackTrace, StringComparison.Ordinal);
            }

            public override bool Equals(object obj) {
                return obj is ExceptionSignature other && Equals(other);
            }

            public override int GetHashCode() {
                return HashCode.Combine(ExceptionType, Message, StackTrace);
            }
        }
    }
}
