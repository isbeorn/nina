#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

global using NUnit.Framework;
using NINA.Core.Utility;

[SetUpFixture]
public class Init {
    [OneTimeSetUp]
    public void LoadAllNativeDlls() {
        Logger.Info($"Preloading Native DLLs. The environment is x64: {Environment.Is64BitProcess}");
        Logger.Info(Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "External", "x64", Path.Combine("SOFA", "SOFAlib.dll")));
        DllLoader.LoadDll(Path.Combine("SOFA", "SOFAlib.dll"));
        Logger.Info(Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "External", "x64", Path.Combine("NOVAS", "NOVAS31lib.dll")));
        DllLoader.LoadDll(Path.Combine("NOVAS", "NOVAS31lib.dll"));
        Logger.Info("Native DLLs preloaded.");
    }
}