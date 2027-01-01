#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System.Data.SQLite;

namespace NINA.Test.Database {
    internal static class EarthRotationTestDatabase {
        public static void CreateEmpty(string databasePath) {
            using var connection = new SQLiteConnection($"Data Source={databasePath};Pooling=False;");
            connection.Open();

            using var command = connection.CreateCommand();
            // Preserve Migration/1.sql's INT primary key and its index for query-plan assertions.
            command.CommandText = @"
CREATE TABLE earthrotationparameters (
    date INT,
    modifiedjuliandate REAL,
    x REAL,
    y REAL,
    ut1_utc REAL,
    lod REAL,
    dx REAL,
    dy REAL,
    PRIMARY KEY(date)
);
PRAGMA user_version = 16;
";
            command.ExecuteNonQuery();
        }
    }
}