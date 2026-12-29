-- Check physical rows before the aggregate views can hide gaps, unreferenced
-- children or a mixture of local and network decisions. The replay codec
-- separately validates every action, vote, rules edition and transfer digest.
WITH
positions AS (
    SELECT d.*, row_number() OVER (PARTITION BY attempt, revision ORDER BY position) AS expected
    FROM decision d
),
revisions AS (
    SELECT n.*, row_number() OVER (PARTITION BY attempt ORDER BY revision) AS expected
    FROM network_commit n
),
batches AS (
    SELECT attempt, revision, count(*) AS steps,
           (array_agg(payload->>'Seat' ORDER BY position DESC))[1] AS last_seat
    FROM decision WHERE revision IS NOT NULL GROUP BY attempt, revision
)
SELECT CASE
    WHEN current_setting('fsync') <> 'on'
      OR current_setting('synchronous_commit') <> 'on'
      OR current_setting('full_page_writes') <> 'on'
      OR current_setting('wal_sync_method') <> 'fsync'
      OR current_setting('wal_level') NOT IN ('replica', 'logical')
        THEN 'durability'
    WHEN (SELECT count(*) FROM campaign) <> 1 THEN 'campaign'
    WHEN EXISTS (
        SELECT FROM campaign c
        WHERE (kind = 'solo') <> (party_size = 1)
           OR (kind <> 'solo' AND (mode IS NOT NULL OR challenge IS NOT NULL))
           OR party_size <> (SELECT count(*) FROM hero)
    ) OR EXISTS (
        SELECT FROM hero h LEFT JOIN campaign c USING (attempt)
        WHERE c.attempt IS NULL OR h.seat NOT BETWEEN 0 AND c.party_size - 1
    ) THEN 'roster'
    WHEN EXISTS (
        SELECT FROM campaign c LEFT JOIN network_owner o USING (attempt)
        WHERE (c.kind = 'network') <> (o.attempt IS NOT NULL)
           OR (c.kind = 'network') <> (c.history_length IS NULL)
           OR c.history_length <> (SELECT count(*) FROM decision)
           OR o.revision <> (SELECT count(*) FROM network_commit)
    ) OR EXISTS (
        SELECT FROM network_owner o LEFT JOIN campaign c USING (attempt)
        LEFT JOIN hero h ON h.attempt = o.attempt AND h.seat = o.host
        WHERE c.attempt IS NULL OR h.attempt IS NULL
    ) THEN 'journal'
    WHEN EXISTS (
        SELECT FROM positions d LEFT JOIN campaign c USING (attempt)
        LEFT JOIN network_commit n ON n.attempt = d.attempt AND n.revision = d.revision
        WHERE c.attempt IS NULL OR d.position <> d.expected
           OR (c.kind = 'network') <> (d.revision IS NOT NULL)
           OR (d.revision IS NOT NULL AND n.revision IS NULL)
           OR CASE WHEN c.kind = 'solo'
                THEN json_typeof(d.payload->'action') IS DISTINCT FROM 'string' OR d.payload->'party' IS NOT NULL
                ELSE json_typeof(d.payload->'party') IS DISTINCT FROM 'string' OR d.payload->'action' IS NOT NULL
              END
    ) THEN 'decisions'
    WHEN EXISTS (
        SELECT FROM revisions r LEFT JOIN network_owner o USING (attempt)
        LEFT JOIN batches b ON b.attempt = r.attempt AND b.revision = r.revision
        LEFT JOIN hero h ON h.attempt = r.attempt AND h.seat = r.seat
        WHERE o.attempt IS NULL OR h.attempt IS NULL OR r.revision <> r.expected
           OR b.steps IS NULL OR b.steps NOT BETWEEN 1 AND 5 OR b.last_seat IS DISTINCT FROM r.seat::text
    ) THEN 'commits'
    -- A cleared or never-created chronicle is valid. Orphaned rows are not.
    WHEN (NOT EXISTS (SELECT FROM chronicle) AND
          (EXISTS (SELECT FROM attempt) OR EXISTS (SELECT FROM best_time) OR EXISTS (SELECT FROM discovery)))
      OR EXISTS (SELECT FROM (SELECT position, row_number() OVER (ORDER BY position) n FROM attempt) a WHERE position <> n)
      OR EXISTS (SELECT FROM (SELECT position, row_number() OVER (ORDER BY position) n FROM best_time) b WHERE position <> n)
      OR EXISTS (SELECT FROM attempt WHERE jsonb_typeof("Start") IS DISTINCT FROM 'object')
      OR EXISTS (SELECT FROM best_time WHERE jsonb_typeof("Group"->'Start') IS DISTINCT FROM 'object'
                     OR jsonb_typeof("Map") IS DISTINCT FROM 'object')
        THEN 'chronicle'
    ELSE 'ok'
END
