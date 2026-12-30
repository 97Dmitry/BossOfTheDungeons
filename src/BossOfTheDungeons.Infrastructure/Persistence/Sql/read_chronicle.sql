-- run_book hides missing ordinals and returns no rows without a header.
-- Check the underlying rows in the same snapshot before a checkpoint or
-- retry can mistake damage for an empty archive and replace it.
SELECT CASE
    WHEN (NOT EXISTS (SELECT FROM chronicle) AND
          (EXISTS (SELECT FROM attempt) OR EXISTS (SELECT FROM best_time) OR EXISTS (SELECT FROM discovery)))
      OR EXISTS (SELECT FROM (SELECT position, row_number() OVER (ORDER BY position) n FROM attempt) a WHERE position <> n)
      OR EXISTS (SELECT FROM (SELECT position, row_number() OVER (ORDER BY position) n FROM best_time) b WHERE position <> n)
      OR EXISTS (SELECT FROM attempt WHERE jsonb_typeof("Start") IS DISTINCT FROM 'object')
      OR EXISTS (SELECT FROM best_time WHERE jsonb_typeof("Group"->'Start') IS DISTINCT FROM 'object'
                     OR jsonb_typeof("Map") IS DISTINCT FROM 'object')
        THEN 'invalid'
    ELSE (SELECT document::text FROM run_book)
END
