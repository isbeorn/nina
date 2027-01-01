#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Astrometry;
using NINA.Core.Enum;
using NINA.Core.Utility;
using NINA.Image.ImageData;
using System;
using System.Globalization;
using System.Linq;
using static NINA.Image.FileFormat.FITS.CfitsioNative;

namespace NINA.Image.FileFormat.FITS {
    public class CFitsioFITS {
        private readonly nint filePtr;

        private delegate int PixelWriter(nint filePtr, long numberOfPixels, out int status);

        /// <remarks>
        /// When a card does not fit into the header anymore, cfitsio inserts a block and moves everything behind it. With metadata at hand the
        /// complete header is therefore written before the pixels.
        /// </remarks>
        private CFitsioFITS(string filePath, BITPIX bitpix, int width, int height, COMPRESSION compression, PixelWriter writePixels, ImageMetaData metaData = null) {
            CfitsioNative.fits_create_diskfile(out filePtr, filePath, out var status);
            CheckStatus("fits_create_diskfile", status);

            try {
                if (compression != COMPRESSION.NOCOMPRESS) {
                    CfitsioNative.fits_set_compression_type(filePtr, compression, out status);
                    CheckStatus("fits_set_compression_type", status);
                }

                CfitsioNative.fits_create_img(filePtr, bitpix, 2, new int[] { width, height }, out status);
                CheckStatus("fits_create_img", status);

                IGenericMetaDataHeader[] genericHeaders = metaData?.GetValidGenericHeaders();
                bool isHeaderFirst = metaData != null && !genericHeaders.Any(DescribesPixelData);
                if (isHeaderFirst) {
                    TryPopulateHeaderCards(metaData, genericHeaders);
                    // Close adds the cards CHECKSUM and DATASUM. Without space for them the file is only written slower.
                    CfitsioNative.fits_set_hdrsize(filePtr, 2, out status);
                    LogErrorStatus("fits_set_hdrsize", status);
                }

                writePixels(filePtr, width * height, out status);
                CheckStatus("fits_write_img", status);

                if (metaData != null && !isHeaderFirst) {
                    TryPopulateHeaderCards(metaData, genericHeaders);
                }
            } catch {
                // The caller gets no instance to close, so the file handle has to be released here
                CfitsioNative.fits_close_file(filePtr, out _);
                throw;
            }
        }

        public CFitsioFITS(string filePath, ushort[] data, int width, int height, COMPRESSION compression = COMPRESSION.NOCOMPRESS)
            : this(filePath, data, width, height, compression, null) {
        }

        /// <summary>
        /// Writes the pixels and the header cards of the metadata
        /// </summary>
        internal CFitsioFITS(string filePath, ushort[] data, int width, int height, COMPRESSION compression, ImageMetaData metaData)
            : this(filePath, BITPIX.USHORT_IMG, width, height, compression,
                  (nint file, long count, out int status) => CfitsioNative.fits_write_img(file, DATATYPE.TUSHORT, 1, count, data, out status), metaData) {
        }

        public CFitsioFITS(string filePath, uint[] data, int width, int height, COMPRESSION compression = COMPRESSION.NOCOMPRESS)
            : this(filePath, BITPIX.ULONG_IMG, width, height, compression,
                  (nint file, long count, out int status) => CfitsioNative.fits_write_img_uint(file, DATATYPE.TUINT, 1, count, data, out status)) {
        }

        public CFitsioFITS(string filePath, int[] data, int width, int height, COMPRESSION compression = COMPRESSION.NOCOMPRESS)
            : this(filePath, data, width, height, compression, null) {
        }

        /// <summary>
        /// Writes the pixels and the header cards of the metadata
        /// </summary>
        internal CFitsioFITS(string filePath, int[] data, int width, int height, COMPRESSION compression, ImageMetaData metaData)
            : this(filePath, BITPIX.LONG_IMG, width, height, compression,
                  (nint file, long count, out int status) => CfitsioNative.fits_write_img_int(file, DATATYPE.TINT, 1, count, data, out status), metaData) {
        }

        public CFitsioFITS(string filePath, float[] data, int width, int height, COMPRESSION compression = COMPRESSION.NOCOMPRESS)
            : this(filePath, BITPIX.FLOAT_IMG, width, height, compression,
                  (nint file, long count, out int status) => CfitsioNative.fits_write_img_float(file, DATATYPE.TFLOAT, 1, count, data, out status)) {
        }

        public CFitsioFITS(string filePath, double[] data, int width, int height, COMPRESSION compression = COMPRESSION.NOCOMPRESS)
            : this(filePath, BITPIX.DOUBLE_IMG, width, height, compression,
                  (nint file, long count, out int status) => CfitsioNative.fits_write_img_double(file, DATATYPE.TDOUBLE, 1, count, data, out status)) {
        }

        /// <summary>
        /// Keywords that cfitsio itself uses to describe, scale, compress or checksum the data. They can come from a loaded file.
        /// Written before the pixels they would change how the pixels are stored. All table keywords start with T and all compression keywords with Z.
        /// cfitsio removes the prefix HIERARCH from short keywords, so it can hide any of them.
        /// </summary>
        private static bool DescribesPixelData(IGenericMetaDataHeader header) {
            string keyword = header.Key.Trim().ToUpperInvariant();
            return keyword.StartsWith('T')
                || keyword.StartsWith('Z')
                || keyword.StartsWith("NAXIS", StringComparison.Ordinal)
                || keyword.StartsWith("HIERARCH", StringComparison.Ordinal)
                || keyword is "SIMPLE" or "BITPIX" or "EXTEND" or "BZERO" or "BSCALE" or "BLANK" or "PCOUNT" or "GCOUNT" or "GROUPS" or "XTENSION" or "END" or "CHECKSUM" or "DATASUM";
        }

        public void AddHeader(string keyword, string value, string comment) {
            CfitsioNative.fits_update_key_str(filePtr, keyword, value, comment, out var status);
            LogErrorStatus($"fits_update_key_str for {keyword}", status);
        }

        public void AddHeader(string keyword, uint value, string comment) {
            CfitsioNative.fits_update_key_lng(filePtr, keyword, value, comment, out var status);
            LogErrorStatus($"fits_update_key_lng for {keyword}", status);
        }

        public void AddHeader(string keyword, int value, string comment) {
            CfitsioNative.fits_update_key_lng(filePtr, keyword, value, comment, out var status);
            LogErrorStatus($"fits_update_key_lng for {keyword}", status);
        }

        public void AddHeader(string keyword, double value, string comment) {
            CfitsioNative.fits_update_key_dbl(filePtr, keyword, ref value, comment, out var status);
            LogErrorStatus($"fits_update_key_dbl for {keyword}", status);
        }

        public void AddHeader(string keyword, bool value, string comment) {
            CfitsioNative.fits_update_key_log(filePtr, keyword, value ? 1 : 0, comment, out var status);
            LogErrorStatus($"fits_update_key_log for {keyword}", status);
        }

        public void AddHeader(string keyword, DateTime value, string comment) {
            AddHeader(keyword, value.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture), comment);
        }

        public void Close() {
            int status;

            CfitsioNative.fits_write_chksum(filePtr, out status);
            LogErrorStatus("fits_write_chksum", status);

            CfitsioNative.fits_close_file(filePtr, out status);
            CheckStatus("fits_close_file", status);
        }

        public void PopulateHeaderCards(ImageMetaData metaData) {
            AddMetaDataCards(metaData);
            AddGenericHeaders(metaData.GetValidGenericHeaders());
        }

        /// <summary>
        /// Adds as many cards as possible. The pixels must be saved whatever is wrong with the metadata, so errors are only logged.
        /// </summary>
        private void TryPopulateHeaderCards(ImageMetaData metaData, IGenericMetaDataHeader[] genericHeaders) {
            try {
                AddMetaDataCards(metaData);
            } catch (Exception ex) {
                Logger.Error("The image is saved with an incomplete FITS header", ex);
            }

            AddGenericHeaders(genericHeaders);
        }

        private void AddMetaDataCards(ImageMetaData metaData) {
            if (!string.IsNullOrWhiteSpace(metaData.Image.ImageType)) {
                var imageType = metaData.Image.ImageType;
                if (imageType == "SNAPSHOT") { imageType = "LIGHT"; }
                AddHeader("IMAGETYP", imageType, "Type of exposure");
            }

            if (!double.IsNaN(metaData.Image.ExposureTime)) {
                AddHeader("EXPOSURE", metaData.Image.ExposureTime, "[s] Exposure duration");
                AddHeader("EXPTIME", metaData.Image.ExposureTime, "[s] Exposure duration");
            }

            if (metaData.Image.ExposureStart > DateTime.MinValue) {
                AddHeader("DATE-LOC", metaData.Image.ExposureStart.ToLocalTime(), "Time of observation (local)");
                AddHeader("DATE-OBS", metaData.Image.ExposureStart.ToUniversalTime(), "Time of observation (UTC)");
                AddHeader("MJD-OBS", metaData.Image.ExposureStart.ToMJD(), "Modified Julian Date of observation");
            }

            if (metaData.Image.ExposureMidPoint > DateTime.MinValue) {
                // Section 8.4.1 https://fits.gsfc.nasa.gov/standard40/fits_standard40aa-le.pdf
                // Calendar date of the midpoint of the observation, expressed in the same way as the DATE-OBS keyword.
                AddHeader("DATE-AVG", metaData.Image.ExposureMidPoint, "Averaged midpoint time (UTC)");
                AddHeader("MJD-AVG", metaData.Image.ExposureMidPoint.ToMJD(), "Modified Julian Date of averaged midpoint time");
            }

            /* Camera */
            if (metaData.Camera.BinX > 0) {
                AddHeader("XBINNING", metaData.Camera.BinX, "X axis binning factor");
            }

            if (metaData.Camera.BinY > 0) {
                AddHeader("YBINNING", metaData.Camera.BinY, "Y axis binning factor");
            }

            if (metaData.Camera.Gain >= 0) {
                AddHeader("GAIN", metaData.Camera.Gain, "Sensor gain");
            }

            if (metaData.Camera.Offset >= 0) {
                AddHeader("OFFSET", metaData.Camera.Offset, "Sensor gain offset");
            }

            if (!double.IsNaN(metaData.Camera.ElectronsPerADU)) {
                AddHeader("EGAIN", metaData.Camera.ElectronsPerADU, "[e-/ADU] Electrons per A/D unit");
            }

            if (!double.IsNaN(metaData.Camera.PixelSize)) {
                double pixelX = metaData.Camera.PixelSize * Math.Max(metaData.Camera.BinX, 1);
                double pixelY = metaData.Camera.PixelSize * Math.Max(metaData.Camera.BinY, 1);
                AddHeader("XPIXSZ", pixelX, "[um] Pixel X axis size");
                AddHeader("YPIXSZ", pixelY, "[um] Pixel Y axis size");
            }

            if (!string.IsNullOrEmpty(metaData.Camera.Name)) {
                AddHeader("INSTRUME", metaData.Camera.Name, "Imaging instrument name");
            }

            if (!string.IsNullOrEmpty(metaData.Camera.Id)) {
                AddHeader("CAMERAID", metaData.Camera.Id, "Imaging instrument identifier");
            }

            if (!double.IsNaN(metaData.Camera.SetPoint)) {
                AddHeader("SET-TEMP", metaData.Camera.SetPoint, "[degC] CCD temperature setpoint");
            }

            if (!double.IsNaN(metaData.Camera.Temperature)) {
                AddHeader("CCD-TEMP", metaData.Camera.Temperature, "[degC] CCD temperature");
            }

            if (!string.IsNullOrWhiteSpace(metaData.Camera.ReadoutModeName)) {
                AddHeader("READOUTM", metaData.Camera.ReadoutModeName, "Sensor readout mode");
            }

            if (metaData.Camera.SensorType != SensorType.Monochrome && metaData.Camera.BayerPattern != BayerPatternEnum.None) {
                AddHeader("BAYERPAT", metaData.Camera.SensorType.ToString().ToUpper(), "Sensor Bayer pattern");
                AddHeader("XBAYROFF", metaData.Camera.BayerOffsetX, "Bayer pattern X axis offset");
                AddHeader("YBAYROFF", metaData.Camera.BayerOffsetY, "Bayer pattern Y axis offset");
            }

            if (metaData.Camera.USBLimit > -1) {
                AddHeader("USBLIMIT", metaData.Camera.USBLimit, "Camera-specific USB setting");
            }

            /* Telescope */
            if (!string.IsNullOrWhiteSpace(metaData.Telescope.Name)) {
                AddHeader("TELESCOP", metaData.Telescope.Name, "Name of telescope");
            }

            if (!double.IsNaN(metaData.Telescope.FocalLength) && metaData.Telescope.FocalLength > 0) {
                AddHeader("FOCALLEN", metaData.Telescope.FocalLength, "[mm] Focal length");
            }

            if (!double.IsNaN(metaData.Telescope.FocalRatio) && metaData.Telescope.FocalRatio > 0) {
                AddHeader("FOCRATIO", metaData.Telescope.FocalRatio, "Focal ratio");
            }

            if (metaData.Telescope.Coordinates != null) {
                AddHeader("RA", metaData.Telescope.Coordinates.RADegrees, "[deg] RA of telescope");
                AddHeader("DEC", metaData.Telescope.Coordinates.Dec, "[deg] Declination of telescope");
            }

            if (!double.IsNaN(metaData.Telescope.Altitude)) {
                AddHeader("CENTALT", metaData.Telescope.Altitude, "[deg] Altitude of telescope");
            }

            if (!double.IsNaN(metaData.Telescope.Azimuth)) {
                AddHeader("CENTAZ", metaData.Telescope.Azimuth, "[deg] Azimuth of telescope");
            }

            if (!double.IsNaN(metaData.Telescope.Airmass)) {
                AddHeader("AIRMASS", metaData.Telescope.Airmass, "Airmass at frame center (Gueymard 1993)");
            }

            if (metaData.Telescope.SideOfPier != PierSide.pierUnknown) {
                string keyword = "PIERSIDE";
                string comment = "Telescope pointing state";

                if (metaData.Telescope.SideOfPier == PierSide.pierEast) {
                    AddHeader(keyword, "East", comment);
                } else if (metaData.Telescope.SideOfPier == PierSide.pierWest) {
                    AddHeader(keyword, "West", comment);
                }
            }

            /* Observer */
            if (!double.IsNaN(metaData.Observer.Elevation)) {
                AddHeader("SITEELEV", metaData.Observer.Elevation, "[m] Observation site elevation");
            }
            if (!double.IsNaN(metaData.Observer.Latitude)) {
                AddHeader("SITELAT", metaData.Observer.Latitude, "[deg] Observation site latitude");
            }
            if (!double.IsNaN(metaData.Observer.Longitude)) {
                AddHeader("SITELONG", metaData.Observer.Longitude, "[deg] Observation site longitude");
            }
            if (!string.IsNullOrEmpty(metaData.Observer.Name)) {
                AddHeader("OBSERVER", metaData.Observer.Name, "Observer name");
            }
            if (!string.IsNullOrEmpty(metaData.Observer.Observatory)) {
                AddHeader("OBSERVAT", metaData.Observer.Observatory, "Observatory name");
            }
            if (!string.IsNullOrEmpty(metaData.Observer.Site)) {
                AddHeader("SITENAME", metaData.Observer.Site, "Observatory site name");
            }

            /* Filter Wheel */
            if (!string.IsNullOrWhiteSpace(metaData.FilterWheel.Name)) {
                /* fits4win */
                AddHeader("FWHEEL", metaData.FilterWheel.Name, "Filter Wheel name");
            }

            if (!string.IsNullOrWhiteSpace(metaData.FilterWheel.Filter)) {
                /* fits4win */
                AddHeader("FILTER", metaData.FilterWheel.Filter, "Active filter name");
            }

            /* Target */
            if (!string.IsNullOrWhiteSpace(metaData.Target.Name)) {
                AddHeader("OBJECT", metaData.Target.Name, "Name of the object of interest");
            }

            if (metaData.Target.Coordinates != null) {
                AddHeader("OBJCTRA", AstroUtil.HoursToFitsHMS(metaData.Target.Coordinates.RA), "[H M S] RA of imaged object");
                AddHeader("OBJCTDEC", AstroUtil.DegreesToFitsDMS(metaData.Target.Coordinates.Dec), "[D M S] Declination of imaged object");
            }

            if (!double.IsNaN(metaData.Target.PositionAngle)) {
                /* NINA Specific target rotation */
                AddHeader("OBJCTROT", metaData.Target.PositionAngle, "[deg] planned rotation of imaged object");
            }

            /* Focuser */
            if (!string.IsNullOrWhiteSpace(metaData.Focuser.Name)) {
                /* fits4win, SGP */
                AddHeader("FOCNAME", metaData.Focuser.Name, "Focusing equipment name");
            }

            if (metaData.Focuser.Position.HasValue) {
                /* fits4win, SGP */
                AddHeader("FOCPOS", metaData.Focuser.Position.Value, "[step] Focuser position");

                /* MaximDL, several observatories */
                AddHeader("FOCUSPOS", metaData.Focuser.Position.Value, "[step] Focuser position");
            }

            if (!double.IsNaN(metaData.Focuser.StepSize)) {
                /* MaximDL */
                AddHeader("FOCUSSZ", metaData.Focuser.StepSize, "[um] Focuser step size");
            }

            if (!double.IsNaN(metaData.Focuser.Temperature)) {
                /* fits4win, SGP */
                AddHeader("FOCTEMP", metaData.Focuser.Temperature, "[degC] Focuser temperature");

                /* MaximDL, several observatories */
                AddHeader("FOCUSTEM", metaData.Focuser.Temperature, "[degC] Focuser temperature");
            }

            /* Rotator */
            if (!string.IsNullOrEmpty(metaData.Rotator.Name)) {
                /* NINA */
                AddHeader("ROTNAME", metaData.Rotator.Name, "Rotator equipment name");
            }

            if (!double.IsNaN(metaData.Rotator.MechanicalPosition)) {
                /* fits4win */
                AddHeader("ROTATOR", metaData.Rotator.MechanicalPosition, "[deg] Mechanical rotator angle");

                /* MaximDL, several observatories */
                AddHeader("ROTATANG", metaData.Rotator.MechanicalPosition, "[deg] Mechanical rotator angle");
            }

            if (!double.IsNaN(metaData.Rotator.StepSize)) {
                /* NINA */
                AddHeader("ROTSTPSZ", metaData.Rotator.StepSize, "[deg] Rotator step size");
            }

            /* Weather Data */
            if (!double.IsNaN(metaData.WeatherData.CloudCover)) {
                AddHeader("CLOUDCVR", metaData.WeatherData.CloudCover, "[percent] Cloud cover");
            }

            if (!double.IsNaN(metaData.WeatherData.DewPoint)) {
                AddHeader("DEWPOINT", metaData.WeatherData.DewPoint, "[degC] Dew point");
            }

            if (!double.IsNaN(metaData.WeatherData.Humidity)) {
                AddHeader("HUMIDITY", metaData.WeatherData.Humidity, "[percent] Relative humidity");
            }

            if (!double.IsNaN(metaData.WeatherData.Pressure)) {
                AddHeader("PRESSURE", metaData.WeatherData.Pressure, "[hPa] Air pressure");
            }

            if (!double.IsNaN(metaData.WeatherData.SkyBrightness)) {
                AddHeader("SKYBRGHT", metaData.WeatherData.SkyBrightness, "[lux] Sky brightness");
            }

            if (!double.IsNaN(metaData.WeatherData.SkyQuality)) {
                /* fits4win */
                AddHeader("MPSAS", metaData.WeatherData.SkyQuality, "[mags/arcsec^2] Sky quality");
            }

            if (!double.IsNaN(metaData.WeatherData.SkyTemperature)) {
                AddHeader("SKYTEMP", metaData.WeatherData.SkyTemperature, "[degC] Sky temperature");
            }

            if (!double.IsNaN(metaData.WeatherData.StarFWHM)) {
                AddHeader("STARFWHM", metaData.WeatherData.StarFWHM, "Star FWHM");
            }

            if (!double.IsNaN(metaData.WeatherData.Temperature)) {
                AddHeader("AMBTEMP", metaData.WeatherData.Temperature, "[degC] Ambient air temperature");
            }

            if (!double.IsNaN(metaData.WeatherData.WindDirection)) {
                AddHeader("WINDDIR", metaData.WeatherData.WindDirection, "[deg] Wind direction: 0=N, 180=S, 90=E, 270=W");
            }

            if (!double.IsNaN(metaData.WeatherData.WindGust)) {
                AddHeader("WINDGUST", metaData.WeatherData.WindGust * 3.6, "[kph] Wind gust");
            }

            if (!double.IsNaN(metaData.WeatherData.WindSpeed)) {
                AddHeader("WINDSPD", metaData.WeatherData.WindSpeed * 3.6, "[kph] Wind speed");
            }

            //ROWORDER as proposed by Siril at https://free-astro.org/index.php?title=Siril:FITS_orientation
            AddHeader("ROWORDER", "TOP-DOWN", "FITS Image Orientation");

            AddHeader("EQUINOX", 2000.0d, "Equinox of celestial coordinate system");
            AddHeader("SWCREATE", string.Format("N.I.N.A. {0} ({1})", CoreUtil.Version, DllLoader.IsX86() ? "x86" : "x64"), "Software that created this file");
        }

        private void AddGenericHeaders(IGenericMetaDataHeader[] genericHeaders) {
            var reserved = new string[] { "SIMPLE", "BITPIX", "NAXIS", "NAXIS1", "NAXIS2", "BZERO", "EXTEND" };
            foreach (var elem in genericHeaders) {
                if (reserved.Any(elem.Key.Contains)) { continue; }
                switch (elem) {
                    case StringMetaDataHeader s:
                        AddHeader(s.Key, s.Value, s.Comment);
                        break;
                    case UIntMetaDataHeader u:
                        AddHeader(u.Key, u.Value, u.Comment);
                        break;
                    case IntMetaDataHeader i:
                        AddHeader(i.Key, i.Value, i.Comment);
                        break;
                    case DoubleMetaDataHeader d:
                        AddHeader(d.Key, d.Value, d.Comment);
                        break;
                    case BoolMetaDataHeader b:
                        AddHeader(b.Key, b.Value, b.Comment);
                        break;
                    case DateTimeMetaDataHeader d:
                        AddHeader(d.Key, d.Value, d.Comment);
                        break;
                }

            }
        }
    }
}
