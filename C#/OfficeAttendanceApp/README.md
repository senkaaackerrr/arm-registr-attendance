# OfficeAttendanceApp

Клиентское приложение «Система учёта посещений рабочего места офиса»
для ООО «АРМ-регистр» (г. Киржач). Разработано на C# (.NET Framework 4.8,
Windows Forms) с использованием драйвера **Npgsql** для подключения
к базе данных **PostgreSQL**.

## Функции

- Просмотр журнала посещений (таблица `visits`) в `DataGridView`.
- Импорт данных из файлов **CSV** и **Excel (.xlsx)** через быстрый
  бинарный протокол `COPY` (`BeginBinaryImportAsync`) во временную
  таблицу `staging_visits`, с последующим переносом в основные таблицы
  функцией `merge_staging_visits()` — без создания дублей при повторном
  импорте одного и того же файла.
- Отдельная форма расчёта **часов присутствия** по кварталам и за год,
  с выбором года и рабочего места.
- Все операции с базой данных выполняются асинхронно (`async`/`await`).

## Как открыть проект в Visual Studio

1. Откройте `OfficeAttendanceApp.sln` в Visual Studio 2022 (или новее).
2. Восстановите NuGet-пакеты: **Project → Manage NuGet Packages → Restore**
   (используются `Npgsql`, `CsvHelper`, `ClosedXML`, см. `packages.config`).
3. Скопируйте `connectionStrings.config.example` в `connectionStrings.config`
   и укажите параметры подключения к вашему серверу PostgreSQL.
4. Перед первым запуском выполните на сервере PostgreSQL скрипт
   `office_attendance_db.sql` (создание структуры БД и тестовых данных).
5. Нажмите **F5**, чтобы собрать и запустить приложение.

## Структура проекта

```
OfficeAttendanceApp.sln
OfficeAttendanceApp/
├── Program.cs                      — точка входа
├── MainForm.cs / .Designer.cs      — главная форма (журнал посещений, импорт)
├── AttendanceReportForm.cs / .Designer.cs — форма отчёта по часам присутствия
├── Models/ImportRow.cs             — модель строки импортируемого файла
├── App.config                      — конфигурация приложения
├── connectionStrings.config.example — пример строки подключения к БД
└── packages.config                 — зависимости NuGet
```
