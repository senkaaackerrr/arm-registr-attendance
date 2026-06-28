using Npgsql;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OfficeAttendanceApp
{
    public partial class AttendanceReportForm : Form
    {
        private readonly string _conn =
            ConfigurationManager.ConnectionStrings["Default"].ConnectionString;

        private DataTable _reportTable;

        private const string SqlQueryHours = @"
WITH params AS (
    SELECT @year AS report_year
),
quarters AS (
    SELECT
        prm.report_year,
        q AS quarter_num,
        make_timestamp(prm.report_year, (q - 1) * 3 + 1, 1, 0, 0, 0) AS q_start,
        make_timestamp(prm.report_year, (q - 1) * 3 + 1, 1, 0, 0, 0) + interval '3 month' AS q_end
    FROM params prm
    CROSS JOIN (VALUES (1), (2), (3), (4)) AS qs(q)
),
workplace_info AS (
    SELECT
        w.id AS workplace_id, w.workplace_name, d.department_name,
        COALESCE(wn.hours_per_week, 0) AS hours_per_week
    FROM workplaces w
    JOIN departments d ON d.id = w.department_id
    LEFT JOIN workplace_norms wn ON wn.workplace_id = w.id
),
quarter_calc AS (
    SELECT
        qr.quarter_num, wi.workplace_id, wi.workplace_name, wi.department_name,
        COALESCE(visit_calc.employees, 0) AS employees,
        ROUND(COALESCE(visit_calc.hours_sum, 0), 2) AS hours_present
    FROM quarters qr
    CROSS JOIN workplace_info wi
    LEFT JOIN LATERAL (
        SELECT
            COUNT(DISTINCT v.employee_id) AS employees,
            SUM(EXTRACT(EPOCH FROM (
                    LEAST(COALESCE(v.check_out, now()), qr.q_end)
                    - GREATEST(v.check_in, qr.q_start)
                )) / 3600.0) AS hours_sum
        FROM visits v
        WHERE v.workplace_id = wi.workplace_id
          AND v.check_in < qr.q_end
          AND COALESCE(v.check_out, now()) >= qr.q_start
    ) visit_calc ON true
)
SELECT
    department_name AS ""Отдел"",
    workplace_name AS ""Рабочее место"",
    MAX(CASE WHEN quarter_num = 1 THEN employees END) AS ""Сотрудники Q1"",
    MAX(CASE WHEN quarter_num = 1 THEN hours_present END) AS ""Часы Q1"",
    MAX(CASE WHEN quarter_num = 2 THEN employees END) AS ""Сотрудники Q2"",
    MAX(CASE WHEN quarter_num = 2 THEN hours_present END) AS ""Часы Q2"",
    MAX(CASE WHEN quarter_num = 3 THEN employees END) AS ""Сотрудники Q3"",
    MAX(CASE WHEN quarter_num = 3 THEN hours_present END) AS ""Часы Q3"",
    MAX(CASE WHEN quarter_num = 4 THEN employees END) AS ""Сотрудники Q4"",
    MAX(CASE WHEN quarter_num = 4 THEN hours_present END) AS ""Часы Q4"",
    SUM(hours_present) AS ""Итого часов за год""
FROM quarter_calc
GROUP BY workplace_id, workplace_name, department_name
HAVING SUM(hours_present) > 0
ORDER BY department_name, workplace_name;";

        public AttendanceReportForm()
        {
            InitializeComponent();
        }

        private async void AttendanceReportForm_Load(object sender, EventArgs e)
        {
            await FillYearComboAsync();
        }

        private async Task FillYearComboAsync()
        {
            try
            {
                using (var conn = new NpgsqlConnection(_conn))
                {
                    await conn.OpenAsync();
                    const string sql = "SELECT DISTINCT EXTRACT(YEAR FROM check_in)::int AS year FROM visits ORDER BY year;";
                    var cmd = new NpgsqlCommand(sql, conn);
                    var years = new List<int>();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                            years.Add(reader.GetInt32(0));
                    }
                    comboBoxYear.DataSource = years;
                    if (years.Count > 0) comboBoxYear.SelectedIndex = years.Count - 1;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось получить список годов: {ex.Message}", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void FillWorkplaceComboFromTable()
        {
            if (_reportTable == null) return;
            var workplaces = _reportTable.AsEnumerable()
                .Select(r => r.Field<string>("Рабочее место"))
                .Distinct()
                .ToList();
            comboBoxWorkplace.DataSource = workplaces;
        }

        private async void btnGenerate_Click(object sender, EventArgs e)
        {
            if (comboBoxYear.SelectedItem == null)
            {
                MessageBox.Show("Выберите год!", "Внимание",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int currentYear = Convert.ToInt32(comboBoxYear.SelectedItem);

            try
            {
                using (var conn = new NpgsqlConnection(_conn))
                {
                    await conn.OpenAsync();
                    var cmd = new NpgsqlCommand(SqlQueryHours, conn);
                    cmd.Parameters.AddWithValue("year", currentYear);
                    var adapter = new NpgsqlDataAdapter(cmd);

                    _reportTable = new DataTable();
                    adapter.Fill(_reportTable);
                    dataGridView1.DataSource = _reportTable;
                    FillWorkplaceComboFromTable();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка формирования отчёта: {ex.Message}", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void comboBoxWorkplace_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_reportTable == null || comboBoxWorkplace.SelectedItem == null) return;
            string selectedWorkplace = comboBoxWorkplace.SelectedItem.ToString();

            DataRow row = _reportTable.AsEnumerable()
                .FirstOrDefault(r => r.Field<string>("Рабочее место") == selectedWorkplace);
            if (row == null) return;

            lblWorkplace.Text = $"Рабочее место: {row.Field<string>("Рабочее место")} ({row.Field<string>("Отдел")})";
            lblQ1.Text = $"Q1: сотрудников {row["Сотрудники Q1"]}    часов {row["Часы Q1"]} ч";
            lblQ2.Text = $"Q2: сотрудников {row["Сотрудники Q2"]}    часов {row["Часы Q2"]} ч";
            lblQ3.Text = $"Q3: сотрудников {row["Сотрудники Q3"]}    часов {row["Часы Q3"]} ч";
            lblQ4.Text = $"Q4: сотрудников {row["Сотрудники Q4"]}    часов {row["Часы Q4"]} ч";
            lblTotal.Text = $"Итого часов присутствия за год: {row["Итого часов за год"]} ч";
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            Close();
        }
    }
}
