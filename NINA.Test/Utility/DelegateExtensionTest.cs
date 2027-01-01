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
using NINA.Core.Utility.Extensions;
using NUnit.Framework;
using System;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Test.Utility {

    [TestFixture]
    public class DelegateExtensionTest {

        [Test]
        public async Task InvokeAsync_SlowHandlerWithoutDeclaringType_DoesNotThrow() {
            // Compiled expressions belong to no type. Handlers are only logged by name when they take longer than one second.
            var handler = Expression.Lambda<Func<object, EventArgs, Task>>(
                Expression.Block(
                    Expression.Call(typeof(Thread), nameof(Thread.Sleep), null, Expression.Constant(1100)),
                    Expression.Constant(Task.CompletedTask, typeof(Task))),
                Expression.Parameter(typeof(object)),
                Expression.Parameter(typeof(EventArgs))).Compile();

            Func<Task> invoke = () => handler.InvokeAsync(this, EventArgs.Empty);

            await invoke.Should().NotThrowAsync();
        }
    }
}
