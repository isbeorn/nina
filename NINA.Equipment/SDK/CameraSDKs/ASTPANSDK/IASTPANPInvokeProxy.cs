#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System.Runtime.InteropServices;

namespace NINA.Equipment.SDK.CameraSDKs.ASTPANSDK {
    public interface IASTPANPInvokeProxy {
        ASTPAN_RET_TYPE ASTPANCloseCamera(int id);
        ASTPAN_RET_TYPE ASTPANGetAutoConfigInfo(int id, ref ASTPAN_AUTO_CONFIG_INFO pAutoConfigInfo);
        ASTPAN_RET_TYPE ASTPANGetAutoConfigValue(int id, ASTPAN_AUTO_TYPE index, out int value, out int bAuto);
        ASTPAN_RET_TYPE ASTPANGetCameraInfo(out ASTPAN_CAMERA_INFO pCameraInfo, int iCameraIndex);
        ASTPAN_RET_TYPE ASTPANGetCameraInfoByID(int id, out ASTPAN_CAMERA_INFO pCameraInfo);
        ASTPAN_RET_TYPE ASTPANGetConfigValue(int id, ref ASTPAN_CONFIG pConfig, ASTPAN_CFG_TYPE index);
        ASTPAN_RET_TYPE ASTPANGetDataAfterExpMono16(int iCameraID, [Out] ushort[] pBuffer, int lBuffSize);
        ASTPAN_RET_TYPE ASTPANGetExpStatus(int id, out ASTPAN_EXP_TYPE pExpStatus);
        ASTPAN_RET_TYPE ASTPANGetDataAfterExpMono8(int iCameraID, [Out] byte[] pBuffer, int lBuffSize);
        ASTPAN_RET_TYPE ASTPANGetNumOfCameras(out int number);
        ASTPAN_RET_TYPE ASTPANGetVideoDataMono16(int iCameraID, [Out] ushort[] pBuffer, int lBuffSize, int iWaitms);
        ASTPAN_RET_TYPE ASTPANGetVideoDataMono8(int iCameraID, [Out] byte[] pBuffer, int lBuffSize, int iWaitms);
        ASTPAN_RET_TYPE ASTPANInitCamera(int id);
        ASTPAN_RET_TYPE ASTPANOpenCamera(int id);
        ASTPAN_RET_TYPE ASTPANSetAutoConfigValue(int id, ASTPAN_AUTO_TYPE index, int value, int bAuto);
        ASTPAN_RET_TYPE ASTPANSetConfigValue(int id, ref ASTPAN_CONFIG pConfig, ASTPAN_CFG_TYPE index);
        ASTPAN_RET_TYPE ASTPANStartExposure(int id);
        ASTPAN_RET_TYPE ASTPANStartVideoCapture(int id);
        ASTPAN_RET_TYPE ASTPANStopExposure(int id);
        ASTPAN_RET_TYPE ASTPANStopVideoCapture(int id);
    }
}