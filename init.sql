-- PostgreSQL initialisation script for the HighPerfJsonDemo project
-- Run once against your target database (e.g. "highperf") before starting the API.
--
-- Usage:
--   psql -U postgres -d highperf -f init.sql

-- ── Table ──────────────────────────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS users (
    id         BIGSERIAL    PRIMARY KEY,
    name       TEXT,
    age        INT,
    email      TEXT,
    created_at TIMESTAMP
);

-- ── Seed data (100 000 rows) ───────────────────────────────────────────────
-- Uses generate_series for a single-pass bulk insert — much faster than
-- individual INSERTs and avoids temporary table round-trips.
INSERT INTO users (name, age, email, created_at)
SELECT
    'user_' || gs                                   AS name,
    18 + (gs % 62)                                  AS age,       -- ages 18–79
    'user_' || gs || '@example.com'                 AS email,
    TIMESTAMP '2020-01-01 00:00:00'
        + (gs % 2190) * INTERVAL '1 day'            AS created_at -- spread over ~6 years
FROM generate_series(1, 100000) gs;

-- Optional: analyse so the planner has fresh statistics
ANALYZE users;
