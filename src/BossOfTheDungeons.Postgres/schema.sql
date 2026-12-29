-- New installations only. Serialize concurrent service starts on this database.
SELECT pg_advisory_xact_lock(47327501);
DO $$
BEGIN
    IF to_regnamespace('watch') IS NULL THEN
        CREATE SCHEMA watch;
    END IF;
END $$;

CREATE TABLE IF NOT EXISTS watch.players (
    alias text PRIMARY KEY CHECK (char_length(alias) BETWEEN 1 AND 18),
    key_hash bytea NOT NULL UNIQUE CHECK (octet_length(key_hash) = 32),
    enabled boolean NOT NULL DEFAULT true
);
CREATE UNIQUE INDEX IF NOT EXISTS player_names ON watch.players (lower(alias));

CREATE TABLE IF NOT EXISTS watch.entries (
    player text NOT NULL REFERENCES watch.players(alias),
    attempt uuid NOT NULL,
    day integer NOT NULL,
    received timestamptz NOT NULL DEFAULT clock_timestamp(),
    failures smallint NOT NULL DEFAULT 0 CHECK (failures BETWEEN 0 AND 3),
    available timestamptz NOT NULL DEFAULT clock_timestamp(),
    fingerprint bytea NOT NULL CHECK (octet_length(fingerprint) = 32),
    payload bytea CHECK (octet_length(payload) BETWEEN 1 AND 131072),
    state text NOT NULL DEFAULT 'Pending' CHECK (state IN ('Pending','Verified','Rejected','Failed')),
    floors integer CHECK (floors BETWEEN 0 AND 4),
    seals integer CHECK (seals BETWEEN 0 AND least(floors,3)),
    ticks integer CHECK (ticks >= 0),
    points integer CHECK (points >= 0),
    damage integer CHECK (damage = floors + seals),
    PRIMARY KEY (player, attempt),
    CHECK ((state = 'Failed') = (failures = 3)),
    CHECK ((state = 'Pending') = (payload IS NOT NULL)),
    CHECK (num_nonnulls(floors, seals, ticks, points, damage) =
           CASE WHEN state = 'Verified' THEN 5 ELSE 0 END)
);
CREATE INDEX IF NOT EXISTS next_job ON watch.entries (available, attempt) WHERE state = 'Pending';
CREATE INDEX IF NOT EXISTS daily_budget ON watch.entries (player, day);

-- Personal records are independent. A faster route with fewer seals must
-- never heal the community boss, even when two workers finish concurrently.
CREATE TABLE IF NOT EXISTS watch.best (
    day integer NOT NULL,
    player text NOT NULL,
    attempt uuid NOT NULL,
    points integer NOT NULL,
    damage integer NOT NULL CHECK (damage BETWEEN 0 AND 7),
    PRIMARY KEY (day, player),
    FOREIGN KEY (player, attempt) REFERENCES watch.entries(player, attempt)
);
CREATE INDEX IF NOT EXISTS leaderboard ON watch.best (day, points DESC, player);
