#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Utility;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace NINA.Image.ImageAnalysis {

    public class StarAnnotator : IStarAnnotator {
        public string Name => "NINA";

        public string ContentId => this.GetType().FullName;

        public Task<BitmapSource> GetAnnotatedImage(StarDetectionParams p, StarDetectionResult result, BitmapSource imageToAnnotate, int maxStars = 200, CancellationToken token = default) {
            return Task.Run(() => {
                using (MyStopWatch.Measure()) {
                    using (var newBitmap = GrayConversion.ToGray24(imageToAnnotate)) {
                        using (Graphics graphics = Graphics.FromImage(newBitmap)) {
                            // GDI+ objects must not be shared, because several images can be annotated at the same time
                            using var starBoxPen = new Pen(Brushes.DarkRed, 1);
                            using var regionPen = new Pen(Brushes.LightYellow, 2);
                            using var centroidPen = new Pen(Brushes.DarkBlue, 0.5f);
                            using var textBrush = new SolidBrush(Color.Yellow);
                            using var fontFamily = new FontFamily("Arial");
                            using var font = new Font(fontFamily, 24, FontStyle.Regular, GraphicsUnit.Pixel);

                            // Set smoothing mode for sub pixel rendering
                            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                            var starList = result.StarList;

                            if (starList?.Count > 0) {
                                int offset = 10;
                                float textposx, textposy;

                                if (maxStars > 0 && starList.Count > maxStars) {
                                    starList = new List<DetectedStar>(starList);

                                    starList.Sort((item1, item2) => item2.AverageBrightness.CompareTo(item1.AverageBrightness));
                                    starList = starList.GetRange(0, maxStars);
                                }

                                foreach (var star in starList) {
                                    token.ThrowIfCancellationRequested();
                                    textposx = star.Position.X - offset;
                                    textposy = star.Position.Y - offset;
                                    graphics.DrawRectangle(starBoxPen, new Rectangle(star.BoundingBox.X, star.BoundingBox.Y, star.BoundingBox.Width, star.BoundingBox.Height));
                                    graphics.DrawString(star.HFR.ToString("##.##"), font, textBrush, new PointF(Convert.ToSingle(textposx - 1.5 * offset), Convert.ToSingle(textposy + 2.5 * offset)));

                                    var starX = star.Position.X;
                                    var starY = star.Position.Y;
                                    var length = (float)star.HFR;
                                    
                                    graphics.DrawLine(
                                        centroidPen, starX - length, starY, starX + length, starY);
                                    graphics.DrawLine(
                                        centroidPen, starX, starY - length, starX, starY + length);
                                }
                            }

                            if (p.UseROI) {
                                graphics.DrawRectangle(regionPen, (float)(1 - p.InnerCropRatio) * imageToAnnotate.PixelWidth / 2, (float)(1 - p.InnerCropRatio) * imageToAnnotate.PixelHeight / 2, (float)p.InnerCropRatio * imageToAnnotate.PixelWidth, (float)p.InnerCropRatio * imageToAnnotate.PixelHeight);
                                if (p.OuterCropRatio < 1) {
                                    graphics.DrawRectangle(regionPen, (float)(1 - p.OuterCropRatio) * imageToAnnotate.PixelWidth / 2, (float)(1 - p.OuterCropRatio) * imageToAnnotate.PixelHeight / 2, (float)p.OuterCropRatio * imageToAnnotate.PixelWidth, (float)p.OuterCropRatio * imageToAnnotate.PixelHeight);
                                }
                            }

                            var img = ImageUtility.ConvertBitmap(newBitmap, System.Windows.Media.PixelFormats.Bgr24);

                            img.Freeze();
                            return img;
                        }
                    }
                }
            });
        }
    }
}