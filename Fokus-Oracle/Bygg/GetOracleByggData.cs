using System;
using System.Collections.Generic;
// === ServiceNext build 2026-08-13-V — nyeste kode; verifiser mot siste git-commit ===
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using MigrateFokusToSF.Domain.Models;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using static MigrateFokusToSF.SfContactModule;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;

namespace MigrateFokusToSF
{


    static class GetOracleByggData
    {

        public static void SyncByggFraOracleToSalesForce(SqlConnection conn, OracleConnection oracleConn, string dep, string ocpkey, string apiurl)
        {

            var startTime = DateTime.Now;
            var tokenStart = DateTime.UtcNow;
            string sfToken = MigrateAccount.GetSalesforceTokenProd();

            List<SfContactModule.SfResult> res = Locations1.RunByggSync_Oppdater_Savnede_Bygg(conn, oracleConn, sfToken, ocpkey, apiurl);

            foreach (var r in res)
            {
                LogHelper.WriteLine($"Finns redan: {r.SfId}");
            }
        }

    }
}
