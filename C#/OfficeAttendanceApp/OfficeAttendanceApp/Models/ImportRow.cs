using System;

namespace OfficeAttendanceApp.Models
{
    /// <summary>
    /// Одна строка файла импорта (CSV/Excel) с данными о посещении
    /// рабочего места сотрудником. Соответствует полям технологической
    /// таблицы staging_visits в базе данных PostgreSQL.
    /// </summary>
    public class ImportRow
    {
        public string PassNumber { get; set; }
        public string FullName { get; set; }
        public int? BirthYear { get; set; }
        public string Gender { get; set; }
        public string DepartmentName { get; set; }
        public string Direction { get; set; }
        public string WorkplaceName { get; set; }
        public string Status { get; set; }
        public DateTime? CheckIn { get; set; }
        public DateTime? CheckOut { get; set; }
        public string EntryPoint { get; set; }
        public string Note { get; set; }
    }
}
