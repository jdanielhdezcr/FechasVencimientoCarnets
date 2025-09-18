using System.Configuration;
using System.Data;
using Microsoft.Data.SqlClient;
using ServiceReference1;
using Microsoft.Extensions.Configuration;
using Microsoft.SqlServer.Server;

// Construir configuración desde appsettings.json


namespace FechasVencimientoCarnets {


    internal class Program
        {

        public static void RegistrarCambioEnLog(string cardcode, ObtenerAgremiadoResponse bp, DataRow row,string ConnectionString)
        {
            using (SqlConnection conn = new SqlConnection(ConnectionString))
            {
                conn.Open();
                string query = @"
                    INSERT INTO DATACARD.dbo.LogCambiosFechasSap (
                        fechaRegistro, Carnet, fechaEmisionAnterior, fechaVencimientoAnterior,
                        fechaEmisionNueva, fechaVencmientoNueva
                    ) 
                    VALUES (
                        GETDATE(), @CardCode, @FechaEmisionAnterior, @FechaVencimientoAnterior,
                        @FechaEmisionNueva, @FechaVencimientoNueva
                    )";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@CardCode", cardcode);
                    cmd.Parameters.AddWithValue("@FechaEmisionAnterior", GetDbValue(bp.BusinessPartner.EmisionCarnet) ?? "");
                    cmd.Parameters.AddWithValue("@FechaVencimientoAnterior", GetDbValue(bp.BusinessPartner.VencimientoCarnet) ?? "");
                    cmd.Parameters.AddWithValue("@FechaEmisionNueva", GetDbValue(row[1]));
                    cmd.Parameters.AddWithValue("@FechaVencimientoNueva", GetDbValue(row[2]));
                    cmd.ExecuteNonQuery();
                }
                conn.Close();

            }
        }
        private static object GetDbValue(object value)
        {
            return value != null && value != DBNull.Value ? Convert.ToDateTime(value) : (object)DBNull.Value;
        }

        public static DataTable ObtenerRegistrosActualizados(string connectionString)
        {
            DataTable registros = new DataTable();
            using (var conn = new SqlConnection(connectionString))
            {
                conn.Open();
                //string query = @"
                //    SELECT IDWcarne, IDWfechaexp, IDWFechaVencimiento
                //    FROM IDWabogado_nuevo
                //    WHERE CONVERT(date, IDWFechaModificacion) = CONVERT(date, GETDATE()-1)";
                string query = @" SELECT Carnet, FechaEmision, FechaVencimiento
                    FROM IDWAgremiadosSap
                    WHERE CONVERT(date, FechaModificacion) = CONVERT(date, GETDATE())";

                using (var cmd = new SqlCommand(query, conn))
                {
                    using (var adapter = new SqlDataAdapter(cmd))
                    {
                        adapter.Fill(registros);
                    }
                }
                conn.Close();
            }

            return registros;
        }


        public static void Main(string[] args)
            {
            var configuration = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory()) // opcional, pero útil
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .Build();

            // Leer la cadena de conexión
            string connectionString = configuration.GetConnectionString("DefaultConnection");



            var auth = new WebAuthentication
            {
                UserCode = "jhernandez",
                Password = "colegio"
            };

            using (var servicio = new BusinessPartnerServiceClient())
            {
                
                DataTable dt = ObtenerRegistrosActualizados(connectionString);
                servicio.VaciarTablaTemporalAsync(auth);

                foreach (DataRow row in dt.Rows)
                {
                    string cardcode = row[0].ToString().PadLeft(6, '0');
                    try
                    {
                       

                        // Obtiene información actual del carnet
                        var bp =  servicio.AgremiadoXCarnetAsync(auth, cardcode).Result;

                        // Actualiza las fechas
                        var response =  servicio.ActualizarFechaCarnetAsync(auth, cardcode, Convert.ToDateTime(row[1]), Convert.ToDateTime(row[2]));

                        // Registra el cambio en el log
                        RegistrarCambioEnLog(cardcode, bp, row, connectionString);

                        Console.WriteLine("Carnet " + cardcode + " procesado correctamente");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("Error en el carnet "+cardcode+": " + ex.Message);
                    }
                }



            }
            Console.WriteLine("Proceso terminado. Esperando 10 segundos antes de cerrar...");
            Thread.Sleep(10000); // Espera 10 segundos antes de cerrar la consola
        }

    }

}
