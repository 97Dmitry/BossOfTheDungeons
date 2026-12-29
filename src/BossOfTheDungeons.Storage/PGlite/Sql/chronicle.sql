-- The chronicle can be cleared or repaired without changing the current run.
CREATE TABLE chronicle (
    singleton boolean PRIMARY KEY DEFAULT true CHECK (singleton),
    version integer NOT NULL
);
CREATE TABLE attempt (
    position smallint PRIMARY KEY CHECK (position BETWEEN 1 AND 50),
    "Id" uuid UNIQUE NOT NULL,
    "Start" jsonb NOT NULL,
    "Name" text NOT NULL,
    "Path" text NOT NULL,
    "Decisions" integer NOT NULL,
    "Ticks" integer NOT NULL,
    "Cleared" integer NOT NULL,
    "Crowns" integer NOT NULL,
    "Seals" integer NOT NULL,
    "State" text NOT NULL,
    "Returns" integer NOT NULL,
    "HostGeneration" integer NOT NULL,
    "Transferred" boolean NOT NULL
);
-- A record survives eviction from the last 50 attempts. Its group includes
-- the rules edition, seed, class, party size and Atlas conditions.
CREATE TABLE best_time (
    position integer PRIMARY KEY,
    "Group" jsonb NOT NULL UNIQUE,
    "Id" uuid NOT NULL,
    "Name" text NOT NULL,
    "Path" text NOT NULL,
    "Ticks" integer NOT NULL CHECK ("Ticks" > 0),
    "Map" jsonb NOT NULL,
    "Talents" text[] NOT NULL
);
CREATE TABLE discovery (
    category text NOT NULL CHECK (category IN ('Achievements','Enemies','Events','Skills','Items')),
    value text NOT NULL,
    PRIMARY KEY (category, value)
);

CREATE FUNCTION save_chronicle(book jsonb) RETURNS void LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO chronicle (version) VALUES ((book->>'Version')::int)
        ON CONFLICT (singleton) DO UPDATE SET version = excluded.version;
    DELETE FROM attempt;
    INSERT INTO attempt
        SELECT (jsonb_populate_record(NULL::attempt, item || jsonb_build_object('position', n))).*
        FROM jsonb_array_elements(book->'Attempts') WITH ORDINALITY AS a(item,n);
    DELETE FROM best_time;
    INSERT INTO best_time
        SELECT (jsonb_populate_record(NULL::best_time, item || jsonb_build_object('position', n))).*
        FROM jsonb_array_elements(book->'Records') WITH ORDINALITY AS b(item,n);
    DELETE FROM discovery;
    INSERT INTO discovery
        SELECT category, entry
        FROM jsonb_each((book->'Knowledge') || jsonb_build_object('Achievements',book->'Achievements')) AS groups(category,entries)
        CROSS JOIN LATERAL jsonb_array_elements_text(entries) AS items(entry);
END
$$;

CREATE FUNCTION discoveries(group_name text) RETURNS json LANGUAGE sql STABLE AS $$
    SELECT coalesce(json_agg(value ORDER BY value), '[]') FROM discovery WHERE category = group_name
$$;

CREATE VIEW run_book AS
SELECT json_build_object(
    'Version', version,
    'Attempts', (SELECT coalesce(json_agg(to_jsonb(a) - 'position' ORDER BY position), '[]') FROM attempt a),
    'Records', (SELECT coalesce(json_agg(to_jsonb(b) - 'position' ORDER BY position), '[]') FROM best_time b),
    'Achievements', discoveries('Achievements'),
    'Knowledge', json_build_object('Enemies', discoveries('Enemies'), 'Events', discoveries('Events'),
                                   'Skills', discoveries('Skills'), 'Items', discoveries('Items'))
) AS document FROM chronicle;
