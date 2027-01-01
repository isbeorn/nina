#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace NINA.UITest {

    /// <summary>
    /// Two switch devices, which NINA finds and operates through ASCOM Alpaca. They only listen on the local computer.
    /// The first channel of each device is a read-only gauge, so the position of a switch in a list differs from its channel.
    /// </summary>
    internal sealed class SwitchSimulator : IDisposable {
        public const int DeviceCount = 2;
        public const int SwitchesPerDevice = 4;

        private const int NotImplemented = 0x400;

        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = null };

        private readonly bool[] connected = new bool[DeviceCount];
        private readonly ConcurrentDictionary<(int Device, int Channel), double> values = new();
        private readonly UdpClient discovery = new(new IPEndPoint(IPAddress.Loopback, 0));
        private readonly WebApplication server;

        public SwitchSimulator() {
            var builder = WebApplication.CreateSlimBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            server = builder.Build();
            server.MapGet("/management/apiversions", () => Reply(new[] { 1 }));
            server.MapGet("/management/v1/description", () => Reply(new { ServerName = "UI test", Manufacturer = "", ManufacturerVersion = "", Location = "" }));
            server.MapGet("/management/v1/configureddevices", () => Reply(Enumerable.Range(0, DeviceCount).Select(device => new {
                DeviceName = $"Test switch {device + 1}",
                DeviceType = "Switch",
                DeviceNumber = device,
                UniqueID = GetDeviceId(device)
            })));
            server.MapGet("/api/v1/switch/{device:int}/{member}", Read);
            server.MapPut("/api/v1/switch/{device:int}/{member}", Write);
            server.StartAsync().Wait();

            _ = AnswerDiscovery(new Uri(server.Urls.Single()).Port);
        }

        public int DiscoveryPort => ((IPEndPoint)discovery.Client.LocalEndPoint!).Port;

        public static string GetDeviceId(int device) => $"UITest.Switch.{device + 1}";

        /// <param name="index">The position among the switches of all devices</param>
        public static string GetSwitchName(int index) => GetChannelName(index / SwitchesPerDevice, index % SwitchesPerDevice + 1);

        public double GetSwitchValue(int index) => values.GetValueOrDefault((index / SwitchesPerDevice, index % SwitchesPerDevice + 1));

        public void Dispose() {
            discovery.Dispose();
            server.DisposeAsync().AsTask().Wait();
        }

        private static string GetChannelName(int device, int channel) => channel == 0 ? $"Gauge {device + 1}" : $"Item {device + 1}.{channel}";

        private async Task AnswerDiscovery(int port) {
            byte[] answer = Encoding.ASCII.GetBytes($"{{\"AlpacaPort\":{port}}}");
            try {
                while (true) {
                    var request = await discovery.ReceiveAsync();
                    if (Encoding.ASCII.GetString(request.Buffer).StartsWith("alpacadiscovery")) {
                        await discovery.SendAsync(answer, request.RemoteEndPoint);
                    }
                }
            } catch (Exception ex) when (ex is ObjectDisposedException or SocketException) {
                // The test has ended
            }
        }

        private IResult Read(int device, string member, int id = 0) {
            return member.ToLowerInvariant() switch {
                "connected" => Reply(connected[device]),
                "name" => Reply($"Test switch {device + 1}"),
                "description" or "driverinfo" => Reply("Switch of the UI tests"),
                "driverversion" => Reply("1.0"),
                "interfaceversion" => Reply(2),
                "supportedactions" => Reply(Array.Empty<string>()),
                "maxswitch" => Reply(SwitchesPerDevice + 1),
                "canwrite" => Reply(id > 0),
                "getswitchname" or "getswitchdescription" => Reply(GetChannelName(device, id)),
                "getswitchvalue" => Reply(values.GetValueOrDefault((device, id))),
                "minswitchvalue" => Reply(0d),
                "maxswitchvalue" => Reply(10d),
                "switchstep" => Reply(1d),
                _ => Reply(null, NotImplemented)
            };
        }

        private async Task<IResult> Write(int device, string member, HttpRequest request) {
            var form = await request.ReadFormAsync();
            switch (member.ToLowerInvariant()) {
                case "connected":
                    connected[device] = bool.Parse(form["Connected"]!);
                    return Reply(null);
                case "setswitchvalue":
                    values[(device, int.Parse(form["Id"]!))] = double.Parse(form["Value"]!, CultureInfo.InvariantCulture);
                    return Reply(null);
                default:
                    return Reply(null, NotImplemented);
            }
        }

        private static IResult Reply(object? value, int error = 0) {
            return Results.Json(new {
                Value = value,
                ClientTransactionID = 0,
                ServerTransactionID = 0,
                ErrorNumber = error,
                ErrorMessage = error == 0 ? "" : "Not implemented"
            }, JsonOptions);
        }
    }
}
