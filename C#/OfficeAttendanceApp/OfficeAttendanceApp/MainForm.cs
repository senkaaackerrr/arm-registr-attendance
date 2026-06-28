using Npgsql;
using OfficeAttendanceApp.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CsvHelper;
using ClosedXML.Excel;

namespace OfficeAttendanceApp
{
    public partial class MainForm : Form
    {
        private readonly string _conn =
            ConfigurationManager.ConnectionStrings["Default"].ConnectionString;

        public MainForm()
        {
            InitializeComponent();
        }

        private async void MainForm_Load(object sender, EventArgs e)
        {
            await RefreshGridAsync();
        }

        private async Task RefreshGridAsync()
        {
            try
            {
                using (var conn = new NpgsqlConnection(_conn))
                {
                    await conn.OpenAsync();
                    const string sql =
                        @"SELECT v.id, v.pass_number, e.full_name AS employee,
                                 d.department_name AS department,
                                 w.workplace_name AS workplace,
                                 v.status, v.check_in, v.check_out
                          FROM visits v
                          JOIN employees e ON e.id = v.employee_id
                          JOIN departments d ON d.id = v.department_id
                          JOIN workplaces w ON w.id = v.workplace_id
                          ORDER BY v.check_in DESC
                          LIMIT 500;";
                    var cmd = new NpgsqlCommand(sql, conn);
                    var adapter = new NpgsqlDataAdapter(cmd);
                    var table = new DataTable();
                    adapter.Fill(table);
                    dataGridView1.DataSource = table;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось загрузить данные: {ex.Message}", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private List<ImportRow> ReadCsv(string filePath)
        {
            var rows = new List<ImportRow>();
            using (var reader = new StreamReader(filePath, Encoding.GetEncoding(1251)))
            using (var csv = new CsvReader(reader, new CsvHelper.Configuration.CsvConfiguration(CultureInfo.InvariantCulture)
            {
                Delimiter = ";",
                HeaderValidated = null,
                MissingFieldFound = null
            }))
            {
                csv.Read();
                csv.ReadHeader();
                while (csv.Read())
                {
                    rows.Add(new ImportRow
                    {
                        PassNumber = csv.GetField(0),
                        FullName = csv.GetField(1),
                        BirthYear = int.TryParse(csv.GetField(2), out var by) ? by : (int?)null,
                        Gender = csv.GetField(3),
                        DepartmentName = csv.GetField(4),
                        Direction = csv.GetField(5),
                        WorkplaceName = csv.GetField(6),
                        Status = csv.GetField(7),
                        CheckIn = ParseDateTime(csv.GetField(8)),
                        CheckOut = ParseDateTime(csv.GetField(9)),
                        EntryPoint = csv.GetField(10),
                        Note = csv.GetField(11)
                    });
                }
            }
            return rows;
        }

        private List<ImportRow> ReadExcel(string filePath)
        {
            var rows = new List<ImportRow>();
            using (var workbook = new XLWorkbook(filePath))
            {
                var ws = workbook.Worksheet(1);
                bool isFirstRow = true;
                foreach (var row in ws.RowsUsed())
                {
                    if (isFirstRow) { isFirstRow = false; continue; }
                    rows.Add(new ImportRow
                    {
                        PassNumber = row.Cell(1).GetString().Trim(),
                        FullName = row.Cell(2).GetString().Trim(),
                        BirthYear = int.TryParse(row.Cell(3).GetString().Trim(), out var by) ? by : (int?)null,
                        Gender = row.Cell(4).GetString().Trim(),
                        DepartmentName = row.Cell(5).GetString().Trim(),
                        Direction = row.Cell(6).GetString().Trim(),
                        WorkplaceName = row.Cell(7).GetString().Trim(),
                        Status = row.Cell(8).GetString().Trim(),
                        CheckIn = ParseDateTime(row.Cell(9).GetString()),
                        CheckOut = ParseDateTime(row.Cell(10).GetString()),
                        EntryPoint = row.Cell(11).GetString().Trim(),
                        Note = row.Cell(12).GetString().Trim()
                    });
                }
            }
            return rows;
        }

        private DateTime? ParseDateTime(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            text = text.Trim();

            string[] formats =
            {
                "dd.MM.yyyy HH:mm:ss",
                "dd.MM.yyyy H:mm",
                "dd.MM.yyyy",
                "yyyy-MM-dd HH:mm:ss",
                "yyyy-MM-dd"
            };

            if (DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                return d;

            // запасной вариант — если формат в файле отличается от ожидаемого
            if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d2))
                return d2;

            return null;
        }

        private async Task<(long Inserted, long Updated)> ImportFileAsync(string filePath)
        {
            string ext = Path.GetExtension(filePath).ToLower();
            List<ImportRow> rows = ext == ".xlsx" ? ReadExcel(filePath) : ReadCsv(filePath);

            int totalRows = rows.Count;
            int rowsWithCheckIn = rows.Count(r => r.CheckIn.HasValue);

            if (totalRows > 0 && rowsWithCheckIn == 0)
            {
                throw new Exception(
                    $"Не удалось распознать ни одной даты входа ни в одной из {totalRows} строк файла. " +
                    "Проверьте формат столбца 'Время входа'.");
            }

            if (rowsWithCheckIn < totalRows * 0.9)
            {
                var result = MessageBox.Show(
                    $"Время входа не распознано в {totalRows - rowsWithCheckIn} из {totalRows} строк. Продолжить импорт?",
                    "Предупреждение", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result != DialogResult.Yes) return (0, 0);
            }

            using (var conn = new NpgsqlConnection(_conn))
            {
                await conn.OpenAsync();
                using (var transaction = await conn.BeginTransactionAsync())
                {
                    try
                    {
                        using (var truncateCmd = new NpgsqlCommand("TRUNCATE staging_visits", conn))
                            await truncateCmd.ExecuteNonQueryAsync();

                        using (var writer = await conn.BeginBinaryImportAsync(
                            "COPY staging_visits (pass_number, full_name, birth_year, gender, " +
                            "department_name, direction, workplace_name, status, check_in, check_out, " +
                            "entry_point, note) FROM STDIN (FORMAT BINARY)"))
                        {
                            int rowIndex = 0;
                            foreach (var r in rows)
                            {
                                try
                                {
                                    await writer.StartRowAsync();
                                    await writer.WriteAsync(r.PassNumber);
                                    await writer.WriteAsync(r.FullName);
                                    if (r.BirthYear.HasValue) await writer.WriteAsync(r.BirthYear.Value); else await writer.WriteNullAsync();
                                    await writer.WriteAsync(r.Gender);
                                    await writer.WriteAsync(r.DepartmentName);
                                    await writer.WriteAsync(r.Direction);
                                    await writer.WriteAsync(r.WorkplaceName);
                                    await writer.WriteAsync(r.Status);
                                    if (r.CheckIn.HasValue) await writer.WriteAsync(r.CheckIn.Value, NpgsqlTypes.NpgsqlDbType.Timestamp); else await writer.WriteNullAsync();
                                    if (r.CheckOut.HasValue) await writer.WriteAsync(r.CheckOut.Value, NpgsqlTypes.NpgsqlDbType.Timestamp); else await writer.WriteNullAsync();
                                    await writer.WriteAsync(r.EntryPoint);
                                    await writer.WriteAsync(r.Note);
                                }
                                catch (Exception rowEx)
                                {
                                    throw new Exception(
                                        $"Ошибка в строке файла №{rowIndex + 2} (пропуск: {r.PassNumber}, ФИО: {r.FullName}): {rowEx.Message}",
                                        rowEx);
                                }
                                rowIndex++;
                            }
                            await writer.CompleteAsync();
                        }

                        long inserted, updated;
                        using (var mergeCmd = new NpgsqlCommand("SELECT * FROM merge_staging_visits()", conn))
                        using (var reader = await mergeCmd.ExecuteReaderAsync())
                        {
                            await reader.ReadAsync();
                            inserted = reader.GetInt64(0);
                            updated = reader.GetInt64(1);
                        }

                        await transaction.CommitAsync();
                        return (inserted, updated);
                    }
                    catch
                    {
                        await transaction.RollbackAsync();
                        throw;
                    }
                }
            }
        }


        private async void btnImport_Click(object sender, EventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Excel/CSV файлы (*.csv;*.xlsx)|*.csv;*.xlsx|CSV (*.csv)|*.csv|Excel (*.xlsx)|*.xlsx",
                Title = "Выберите файл для импорта"
            };

            if (dialog.ShowDialog() != DialogResult.OK) return;

            btnImport.Enabled = false;
            try
            {
                var (inserted, updated) = await ImportFileAsync(dialog.FileName);
                MessageBox.Show($"Импорт завершён.\nДобавлено: {inserted}\nОбновлено: {updated}",
                    "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await RefreshGridAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка импорта: {ex.Message}", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnImport.Enabled = true;
            }
        }

        private async void btnRefresh_Click(object sender, EventArgs e)
        {
            await RefreshGridAsync();
        }

        private void btnReport_Click(object sender, EventArgs e)
        {
            using (var form = new AttendanceReportForm())
            {
                form.ShowDialog(this);
            }
        }

        private void btnExit_Click(object sender, EventArgs e)
        {
            Close();
        }
    }
}
