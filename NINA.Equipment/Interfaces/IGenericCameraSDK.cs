#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Enum;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Equipment.Interfaces {
    public interface IGenericCameraSDK {
        bool Connected { get; }

        void Connect();

        void Disconnect();

        int[] GetBinningInfo();

        (int, int) GetDimensions();

        int GetGain();

        int GetMaxGain();

        int GetMaxOffset();

        int GetMaxUSBLimit();

        int GetMinGain();

        int GetMinOffset();

        int GetMinUSBLimit();

        int GetOffset();

        double GetPixelSize();

        int GetUSBLimit();

        SensorType GetSensorInfo();

        bool SetGain(int value);

        bool SetOffset(int value);

        bool SetUSBLimit(int value);

        double GetMaxExposureTime();

        double GetMinExposureTime();

        DateTime StartExposure(double exposureTime, int width, int height);
        void StopExposure();

        bool SetROI(int startX, int startY, int width, int height, int binning);

        int GetBitDepth();

        (int, int, int, int, int) GetROI();
        bool HasTemperatureReadout();

        bool HasTemperatureControl();

        bool SetCooler(bool onOff);

        bool GetCoolerOnOff();

        bool SetTargetTemperature(double temperature);

        double GetTargetTemperature();

        double GetTemperature();

        double GetCoolerPower();
        
        Task<ushort[]> GetExposure(double exposureTime, int width, int height, CancellationToken ct);
        bool IsExposureReady();

        bool HasDewHeater();
        bool SetDewHeater(int power);        
        bool IsDewHeaterOn();

        void StartVideoCapture(double exposureTime, int width, int height);
        void StopVideoCapture();        
        Task<ushort[]> GetVideoCapture(double exposureTime, int width, int height, CancellationToken ct);
        List<string> GetReadoutModes();
        int GetReadoutMode();
        void SetReadoutMode(int modeIndex);
        bool HasAdjustableFan();
        bool SetFanPercentage(int fanPercentage);
        int GetFanPercentage();
    }
}
