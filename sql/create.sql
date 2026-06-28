-- Сотрудники организации
CREATE TABLE employees (
    id          bigserial PRIMARY KEY,
    full_name   varchar(128) NOT NULL,
    birth_year  int NOT NULL,
    gender      varchar(30),
    UNIQUE (full_name, birth_year, gender)
);

-- Отделы организации
CREATE TABLE departments (
    id               bigserial PRIMARY KEY,
    department_name  varchar(256) UNIQUE NOT NULL,
    direction        varchar(256)            -- направление деятельности отдела
);

-- Рабочие места (кабинеты, столы, посты) в составе отделов
CREATE TABLE workplaces (
    id              bigserial PRIMARY KEY,
    workplace_name  varchar(256) NOT NULL,
    department_id   bigint REFERENCES departments(id),
    UNIQUE (workplace_name, department_id)
);

-- Норма рабочего времени, установленная для рабочего места
CREATE TABLE workplace_norms (
    id              serial PRIMARY KEY,
    workplace_id    bigint REFERENCES workplaces(id) ON DELETE CASCADE,
    hours_per_week  int NOT NULL DEFAULT 40,
    UNIQUE (workplace_id)
);

-- Журнал посещений рабочего места (факты прохода через точку доступа)
CREATE TABLE visits (
    id             bigserial PRIMARY KEY,
    pass_number    varchar(100),                 -- номер пропуска/карты доступа
    employee_id    bigint REFERENCES employees(id),
    department_id  bigint REFERENCES departments(id),
    workplace_id   bigint REFERENCES workplaces(id),
    status         varchar(100),                 -- 'в офисе' / 'завершено' / 'заблокирован'
    check_in       timestamp NOT NULL,            -- время входа
    check_out      timestamp,                     -- время выхода (NULL, если ещё в офисе)
    entry_point    varchar(256),                  -- точка доступа (КПП, турникет, дверь)
    note           varchar(256)                   -- примечание / цель визита
);

CREATE INDEX idx_visit_employee   ON visits(employee_id);
CREATE INDEX idx_visit_workplace  ON visits(workplace_id);
CREATE INDEX idx_visit_department ON visits(department_id);
CREATE INDEX idx_visit_checkin    ON visits(check_in);

ALTER TABLE visits
    ADD CONSTRAINT visits_natural_key
    UNIQUE (pass_number, employee_id, workplace_id, check_in);