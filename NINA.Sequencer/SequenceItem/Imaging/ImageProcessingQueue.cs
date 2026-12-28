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
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Sequencer.SequenceItem.Imaging {

    /// <summary>
    /// Processes exposures one after the other until they are handed over for saving. An instruction lets one image at a time wait for its turn.
    /// </summary>
    internal sealed class ImageProcessingQueue {
        private Task last = Task.CompletedTask;
        private Task turnOfLast = Task.CompletedTask;

        /// <summary>
        /// Processes an image as soon as the image before it is handed over. This does not depend on the instruction, so a finished exposure is also saved when the user stops the sequence.
        /// </summary>
        /// <param name="processImage">Handles its own exceptions</param>
        public void Add(Func<Task> processImage) {
            var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Task turn = Interlocked.Exchange(ref last, finished.Task);
            turnOfLast = turn;

            _ = ProcessInTurn(turn, processImage, finished);
        }

        /// <summary>
        /// Waits while an image waits for its turn.
        /// </summary>
        public Task WaitForTurn(CancellationToken token) {
            return turnOfLast.WaitAsync(token);
        }

        private static async Task ProcessInTurn(Task turn, Func<Task> processImage, TaskCompletionSource finished) {
            try {
                await turn;
                await processImage();
            } finally {
                finished.SetResult();
            }
        }
    }
}
