CREATE FUNCTION save_checkpoint(doc json, expected_digest text, create_only boolean)
RETURNS void LANGUAGE plpgsql AS $$
DECLARE
    id uuid := (doc->>'AttemptId')::uuid;
    kind text := CASE WHEN doc->'NetworkVersion' IS NOT NULL THEN 'network'
                      WHEN doc->'Roster' IS NOT NULL THEN 'party' ELSE 'solo' END;
    previous integer := 0;
BEGIN
    IF expected_digest IS NOT NULL THEN
        SELECT revision INTO STRICT previous FROM network_owner
            WHERE attempt = id AND digest = expected_digest AND status <> 'Transferred' FOR UPDATE;
    ELSE
        IF NOT create_only THEN
            DELETE FROM campaign;
        END IF;
        INSERT INTO campaign (attempt, kind, version, revision, seed, party_size, history_length, mode, challenge)
            VALUES (id, kind, (doc->>'Version')::int, (doc->>'Revision')::int,
                    (doc->>'Seed')::int, coalesce(json_array_length(doc->'Roster'), 1),
                    json_array_length(doc->'Actions'), doc->>'Mode', doc->>'Challenge');
        IF kind = 'solo' THEN
            INSERT INTO hero VALUES (id, 0, doc->>'Name', doc->>'Class');
        ELSE
            INSERT INTO hero
                SELECT id, n - 1, member->>'Name', member->>'Class'
                FROM json_array_elements(doc->'Roster') WITH ORDINALITY AS roster(member,n);
        END IF;
    END IF;

    IF kind <> 'network' THEN
        INSERT INTO decision (attempt, position, payload)
            SELECT id, n, action FROM json_array_elements(doc->'Actions') WITH ORDINALITY AS actions(action,n);
        RETURN;
    END IF;

    INSERT INTO network_owner VALUES (
        id, (doc->>'NetworkVersion')::int, (doc->>'Generation')::int, (doc->>'HostSeat')::int,
        doc->>'Status', (doc->'Transfer')::jsonb, (doc->>'CommittedRevision')::int, doc->>'Digest')
    ON CONFLICT (attempt) DO UPDATE SET
        generation = excluded.generation, host = excluded.host, status = excluded.status,
        transfer = excluded.transfer, revision = excluded.revision, digest = excluded.digest;

    WITH batch AS MATERIALIZED (
        SELECT n, item FROM json_array_elements(doc->'Commits') WITH ORDINALITY AS commits(item,n)
        WHERE n > previous
    ), accepted AS (
        INSERT INTO network_commit
            SELECT id, n, (item->>'Seat')::int, (item->>'RequestId')::uuid, item->>'ActionId' FROM batch
        RETURNING revision
    )
    INSERT INTO decision (attempt, position, revision, payload)
        SELECT id, step, n, action FROM batch JOIN accepted ON revision = n
        CROSS JOIN LATERAL json_array_elements(item->'Decisions') WITH ORDINALITY AS actions(action,step);
END
$$;

CREATE FUNCTION append_decisions(id uuid, saved integer, actions json) RETURNS void LANGUAGE plpgsql AS $$
BEGIN
    UPDATE campaign SET history_length = saved + json_array_length(actions)
        WHERE attempt = id AND history_length = saved;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Stale checkpoint';
    END IF;
    INSERT INTO decision (attempt, position, payload)
        SELECT id, saved + n, action FROM json_array_elements(actions) WITH ORDINALITY AS batch(action,n);
END
$$;

CREATE VIEW party_roster AS
SELECT CASE WHEN count(*) = c.party_size AND max(h.seat) = c.party_size - 1
       THEN json_agg(json_build_object('Name', h.name, 'Class', h.class) ORDER BY h.seat)
       ELSE 'null'::json END AS roster
FROM campaign c JOIN hero h USING (attempt) GROUP BY c.party_size;

CREATE VIEW campaign_history AS
SELECT CASE WHEN count(d.position) = c.history_length AND coalesce(max(d.position), 0) = c.history_length
       THEN coalesce(json_agg(payload ORDER BY d.position) FILTER (WHERE d.position IS NOT NULL), '[]')
       ELSE 'null'::json END AS actions
FROM campaign c LEFT JOIN decision d ON c.attempt = d.attempt AND d.revision IS NULL
GROUP BY c.history_length;

CREATE VIEW network_history AS
SELECT coalesce(json_agg(json_build_object(
    'Seat', c.seat, 'RequestId', c.request_id, 'ActionId', c.action_id, 'Decisions', d.actions)
    ORDER BY c.revision), '[]') AS commits
FROM network_commit c
LEFT JOIN (SELECT revision, json_agg(payload ORDER BY position) AS actions FROM decision
           WHERE revision IS NOT NULL GROUP BY revision) d USING (revision);

-- Produce a transient replay for the same strict codec that checks network transfers.
CREATE VIEW checkpoint AS
SELECT CASE c.kind
    WHEN 'solo' THEN json_build_object(
        'Version', c.version, 'Revision', c.revision, 'AttemptId', c.attempt, 'Seed', c.seed,
        'Name', h.name, 'Class', h.class, 'Mode', c.mode, 'Challenge', c.challenge,
        'Actions', (SELECT actions FROM campaign_history))
    WHEN 'party' THEN json_build_object(
        'Version', c.version, 'Revision', c.revision, 'AttemptId', c.attempt, 'Seed', c.seed,
        'Roster', (SELECT roster FROM party_roster), 'Actions', (SELECT actions FROM campaign_history))
    ELSE json_build_object(
        'NetworkVersion', o.format, 'Version', c.version, 'Revision', c.revision,
        'AttemptId', c.attempt, 'Seed', c.seed, 'Roster', (SELECT roster FROM party_roster),
        'Generation', o.generation, 'HostSeat', o.host, 'Status', o.status, 'Transfer', o.transfer,
        'CommittedRevision', o.revision, 'Commits', (SELECT commits FROM network_history), 'Digest', o.digest)
    END AS document
FROM campaign c LEFT JOIN hero h ON h.seat = 0 LEFT JOIN network_owner o ON c.attempt = o.attempt;
