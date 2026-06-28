INSERT INTO departments (department_name, direction) VALUES
    ('Бухгалтерия',              'Финансовый учёт'),
    ('IT-отдел',                 'Сопровождение информационных систем'),
    ('Отдел продаж',             'Работа с клиентами'),
    ('Отдел кадров',             'Управление персоналом'),
    ('Юридический отдел',        'Правовое сопровождение'),
    ('Канцелярия',               'Документооборот');

INSERT INTO workplaces (workplace_name, department_id) VALUES
    ('Каб. 101, стол 1', 1), ('Каб. 101, стол 2', 1), ('Каб. 101, стол 3', 1),
    ('Каб. 204, стол 1', 2), ('Каб. 204, стол 2', 2), ('Каб. 204, стол 3', 2),
    ('Каб. 110, стол 1', 3), ('Каб. 110, стол 2', 3), ('Каб. 110, стол 3', 3), ('Каб. 110, стол 4', 3),
    ('Каб. 115, стол 1', 4), ('Каб. 115, стол 2', 4),
    ('Каб. 120, стол 1', 5),
    ('Каб. 102, стол 1', 6);

INSERT INTO workplace_norms (workplace_id, hours_per_week)
SELECT id, 40 FROM workplaces;

-- 40 сотрудников, равномерно распределённых по отделам
INSERT INTO employees (full_name, birth_year, gender)
SELECT
    (ARRAY['Соколова','Петров','Кузнецова','Васильев','Михайлова','Орлов','Захарова','Никитин',
           'Морозова','Волков','Лебедева','Фёдоров','Семёнова','Егоров','Романова','Григорьев',
           'Жукова','Виноградов','Тарасова','Климов'])[1 + (n % 20)]
    || ' ' ||
    (ARRAY['А.В.','Д.И.','О.С.','П.Н.','Е.А.','С.К.','М.О.','И.Р.','Т.Г.','Н.П.'])[1 + (n % 10)]
        AS full_name,
    1975 + (n % 30) AS birth_year,
    CASE WHEN n % 2 = 0 THEN 'женский' ELSE 'мужской' END AS gender
FROM generate_series(1, 40) AS n;

-- ~1500 записей о посещениях за период с 01.01.2026 по 30.06.2026
INSERT INTO visits (pass_number, employee_id, department_id, workplace_id, status, check_in, check_out, entry_point, note)
SELECT
    'PR-' || (1000 + e.id)                                            AS pass_number,
    e.id                                                               AS employee_id,
    w.department_id                                                   AS department_id,
    w.id                                                               AS workplace_id,
    'завершено'                                                       AS status,
    d_day + (time '08:00:00' + ((random() * 30)::int) * interval '1 minute') AS check_in,
    d_day + (time '17:00:00' + ((random() * 90)::int) * interval '1 minute') AS check_out,
    (ARRAY['Главный вход', 'КПП-2', 'Служебный вход'])[1 + (e.id % 3)] AS entry_point,
    NULL                                                               AS note
FROM employees e
JOIN workplaces w ON w.id = 1 + ((e.id - 1) % 14)
CROSS JOIN LATERAL (
    SELECT generate_series(date '2026-01-01', date '2026-06-30', interval '1 day')::date AS d_day
) days
WHERE EXTRACT(ISODOW FROM d_day) < 6        -- только рабочие дни (пн-пт)
  AND random() < 0.92                       -- ~92% посещаемость (отпуска/болезни/удалёнка)
ON CONFLICT (pass_number, employee_id, workplace_id, check_in) DO NOTHING;