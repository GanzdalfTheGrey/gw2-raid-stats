-- 2026 Yearly Recap fun stat lineup.
-- Run AFTER migration 038_AddRecapFunStatScope.sql:
--   docker compose exec -T postgres psql -U app -d raidstats < scripts/recap_2026_fun_stats.sql
-- Safe to re-run: existing entries with the same mechanic/boss/years are left alone.
-- Everything here can be edited, reordered or disabled afterwards in Admin -> Recap Fun Stats (year 2026).

INSERT INTO recap_fun_stats
    (id, mechanic_name, display_title, description, is_positive, display_order, is_enabled,
     from_year, to_year, trigger_id, emoji, created_at, updated_at)
SELECT gen_random_uuid(), v.mechanic_name, v.display_title, v.description, v.is_positive, v.display_order, true,
       2026, 2026, v.trigger_id, v.emoji, now(), now()
FROM (VALUES
    -- Harvest Temple CM
    ('Orb Push',         'Orb Pusher Supreme', 'Pushed the most orbs in Harvest Temple. The void owes you rent.',            true,   0, 43488, '🔮'),
    ('MagHail.H',        'Bring an Umbrella',  'Hit by Magic Hail more than anyone. Check the forecast.',                   false,  1, 43488, '🌨️'),
    ('Goop.H',           'Goop Gourmet',       'Ate the most Heart Goop. Nobody else wanted it.',                           false,  2, 43488, '🟢'),
    -- Guardian's Glade
    ('Tank Eaten',       'Croc Snack',         'Eaten by the croc as tank. Delicious, apparently.',                         false,  3, 27124, '🐊'),
    ('LightStk.H',       'Lightning Rod',      'Struck by lightning in Guardian''s Glade more than anyone.',               false,  4, 27124, '⚡'),
    -- Everywhere
    ('Lckt',             'Stun Locked',        'Locked out (stunned, dazed, petrified...) more than anyone this year. On six bosses, nobody else was locked out even once.', false, 5, NULL, '😵'),
    ('DC',               'Connection Lost',    'Disconnected mid-fight more than anyone. Blame the ISP.',                  false,  6, NULL,  '📡'),
    -- Wings 1-8 and strikes
    ('Eye',              'Made Eye Contact',   'Looked straight at Adina''s eye. Repeatedly.',                             false,  7, 22006, '👁️'),
    ('Slash',            'Pinned Down',        'Knocked back or pinned down by Qadim the most.',                            false,  8, 20934, '📌'),
    ('W.Breath',         'Dragon''s Breath',   'Roasted by Qadim''s wyvern fire breath the most.',                         false,  9, 20934, '🔥'),
    ('Dip',              'Skinny Dipper',      'Took a dip in Dhuum''s AoE. Over and over.',                               false, 10, 19450, '🏊'),
    ('Mess Fix',         'Pied Piper',         'Fixated by Dhuum''s messengers the most. They just love you.',             true,  11, 19450, '📨'),
    ('Refl.Jump Shards', 'Shard Collector',    'Hit by Matthias''s reflected jump shards more than the rest of the squad combined.', false, 12, 16115, '🪞'),
    ('Shield.C',         'Shield Hoarder',     'Collected the most shields on Conjured Amalgamate.',                        true,  13, 43974, '🛡️'),
    ('Orb caught',       'Certified Pylon',    'Held down a pylon on Qadim the Peerless and caught the most Critical Mass orbs.', true, 14, 22000, '🔋'),
    ('Got up',           'Comeback Kid',       'Went down and got back up the most on Cardinal Sabir.',                    true,  15, 21964, '🧟'),
    ('FulAura.H',        'Aura Farmer',        'Zapped by Decima''s Fulgent Aura more than anyone.',                       false, 16, 26774, '✨'),
    ('ChorThun.H',       'Thunderstruck',      'Hit by Decima''s Chorus of Thunder twice as often as anyone else.',        false, 17, 26774, '🎸'),
    ('EnvGaze.Strip',    'Green with Envy',    'Had your boons stripped by Envious Gaze in Temple of Febe. Four times more than anyone else.', false, 18, 25989, '💚')
) AS v(mechanic_name, display_title, description, is_positive, display_order, trigger_id, emoji)
ON CONFLICT DO NOTHING;

-- Hand-picked: portals aren't in the logs, so Rikka gets the award outright.
INSERT INTO recap_fun_stats
    (id, mechanic_name, display_title, description, is_positive, display_order, is_enabled,
     from_year, to_year, trigger_id, emoji, manual_winner, manual_value, created_at, updated_at)
VALUES
    (gen_random_uuid(), 'Manual: Portals', 'Resident Rikka', 'Portal service for the whole squad, all year long. Nobody comes close.',
     true, 19, true, 2026, 2026, NULL, '🌀', 'Rikka.3106', '∞ portals', now(), now())
ON CONFLICT DO NOTHING;
