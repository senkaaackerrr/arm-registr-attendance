CREATE TABLE IF NOT EXISTS staging_visits (
    pass_number      varchar(100),
    full_name        varchar(128),
    birth_year       int,
    gender           varchar(30),
    department_name  varchar(256),
    direction        varchar(256),
    workplace_name   varchar(256),
    status           varchar(100),
    check_in         timestamp,
    check_out        timestamp,
    entry_point      varchar(256),
    note             varchar(256)
);

CREATE OR REPLACE FUNCTION merge_staging_visits()
RETURNS TABLE(inserted_count bigint, updated_count bigint) AS $$
DECLARE
    v_inserted bigint := 0;
    v_updated  bigint := 0;
BEGIN
    -- 3.1. Сотрудники
    INSERT INTO employees (full_name, birth_year, gender)
    SELECT DISTINCT full_name, birth_year, gender
    FROM staging_visits
    WHERE full_name IS NOT NULL
    ON CONFLICT (full_name, birth_year, gender) DO NOTHING;

    -- 3.2. Отделы
    INSERT INTO departments (department_name, direction)
    SELECT DISTINCT department_name, direction
    FROM staging_visits
    WHERE department_name IS NOT NULL
    ON CONFLICT (department_name) DO NOTHING;

    -- 3.3. Рабочие места
    INSERT INTO workplaces (workplace_name, department_id)
    SELECT DISTINCT s.workplace_name, d.id
    FROM staging_visits s
    JOIN departments d ON d.department_name = s.department_name
    WHERE s.workplace_name IS NOT NULL
    ON CONFLICT (workplace_name, department_id) DO NOTHING;

    -- 3.4. Норма времени по умолчанию для новых рабочих мест
    INSERT INTO workplace_norms (workplace_id, hours_per_week)
    SELECT w.id, 40
    FROM workplaces w
    WHERE NOT EXISTS (SELECT 1 FROM workplace_norms wn WHERE wn.workplace_id = w.id)
    ON CONFLICT (workplace_id) DO NOTHING;

    -- 3.5. Посещения — добавление новых и обновление изменившихся
    WITH upsert AS (
        INSERT INTO visits (
            pass_number, employee_id, department_id, workplace_id,
            status, check_in, check_out, entry_point, note
        )
        SELECT
            s.pass_number, e.id, d.id, w.id,
            s.status, s.check_in, s.check_out, s.entry_point, s.note
        FROM staging_visits s
        JOIN employees e   ON e.full_name = s.full_name
                           AND e.birth_year = s.birth_year
                           AND e.gender = s.gender
        JOIN departments d ON d.department_name = s.department_name
        JOIN workplaces w  ON w.workplace_name = s.workplace_name AND w.department_id = d.id
        ON CONFLICT (pass_number, employee_id, workplace_id, check_in)
        DO UPDATE SET
            status    = EXCLUDED.status,
            check_out = EXCLUDED.check_out,
            note      = EXCLUDED.note
        WHERE visits.status    IS DISTINCT FROM EXCLUDED.status
           OR visits.check_out IS DISTINCT FROM EXCLUDED.check_out
        RETURNING (xmax = 0) AS is_insert
    )
    SELECT
        COUNT(*) FILTER (WHERE is_insert),
        COUNT(*) FILTER (WHERE NOT is_insert)
    INTO v_inserted, v_updated
    FROM upsert;

    RETURN QUERY SELECT v_inserted, v_updated;
END;
$$ LANGUAGE plpgsql;
