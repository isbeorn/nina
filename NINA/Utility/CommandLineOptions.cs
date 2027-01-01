#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using CommandLine;
using CommandLine.Text;
using System;
using System.Collections.Generic;

namespace NINA.Utility {

#nullable enable

    public class CommandLineOptions : ICommandLineOptions {

        class Options {
            [Option(shortName: 'p', longName: "profileid", Required = false, HelpText = "Load profile by given id at startup.")]            
            public string? ProfileId { get; set; }

            [Option(shortName: 's', longName: "sequencefile", Required = false, HelpText = "Load a sequence file at startup.")]
            public string? SequenceFile { get; set; }

            [Option(shortName: 'r', longName: "runsequence", Default = false, HelpText = "Automatically start a sequence loaded with -s and switch to Imaging tab.")]
            public bool RunSequence { get; set; }

            [Option(shortName: 'x', longName: "exitaftersequence", Default = false, HelpText = "Automatically exit the application after the sequence has been finished.")]
            public bool ExitAfterSequence { get; set; }

            [Option(shortName: 'd', longName: "debug", Default = false, HelpText = "Activates Debug Mode in the application, revealing additional UI elements and features that are available only for development and testing purposes. This mode is intended to assist developers and testers in diagnosing issues, understanding application flow, and verifying UI elements that are not accessible in the standard operation mode.")]
            public bool Debug { get; set; }

            [Option(shortName: 'g', longName: "disable-hardware-acceleration", Default = false, HelpText = "Disables UI hardware acceleration")]
            public bool DisableHardwareAcceleration { get; set; }
        }

        public CommandLineOptions(string[] args) {
            if (args == null) { return; }

            var parser = new Parser(with => with.HelpWriter = null);
            var parserResult = parser.ParseArguments<Options>(args);
            parserResult
              .WithParsed(CaptureOptions)
              .WithNotParsed(errs => DisplayHelp(parserResult, errs));
        }

        public string? ProfileId { get; private set; }
        public string? SequenceFile { get; private set; }
        public bool RunSequence { get; private set; }
        public bool ExitAfterSequence { get; private set; }
        public bool HasErrors { get; private set; }
        public bool Debug { get; private set; }
        public bool DisableHardwareAcceleration { get; private set; }

        private void CaptureOptions(Options opts) {
            ProfileId = opts.ProfileId;
            SequenceFile = opts.SequenceFile;
            RunSequence = opts.RunSequence;
            ExitAfterSequence = opts.ExitAfterSequence;
            Debug = opts.Debug;
            DisableHardwareAcceleration = opts.DisableHardwareAcceleration;
        }

        private void DisplayHelp<T>(ParserResult<T> result, IEnumerable<Error> errs) {
            HasErrors = true;

           var helpText = HelpText.AutoBuild(result);
            Console.WriteLine(string.Empty);
            Console.WriteLine(string.Empty);
            Console.WriteLine(helpText);
        }
    }
}
