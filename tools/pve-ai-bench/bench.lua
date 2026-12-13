--[[ PvE AI bench driver (plan Part 0.1 / 0.2, Lateralus 12 Dec 2026). Adapted from the toolkit's test_selfplay.lua (seaborndan's
  BrokenArrowAI; he gave permission to sample it, 12 Dec 2026): the brain commands team 1 (Bravo, as in our PvE maps) against the
  toolkit's charge-the-nearest baseline on sim_world.lua. Host globals from Program.cs: FA_CLOCK() ms, BENCH_UNITS (AI units at the
  start), BENCH_SECONDS, BENCH_SEED, BENCH_ORDER(line). Prints the per-frame cost of AiTick: worst frame, frames over 2/8/16 ms, total
  per simulated minute. Every order the brain gives goes to BENCH_ORDER for the decision replay (same seed = same orders expected). ]]--
local T = BA_TERRAIN
local cx, cz = (T.x0 + T.x1) / 2, (T.y0 + T.y1) / 2
Vectors = {
  CreateVector3 = function(x, y, z) return { x = x, y = y, z = z } end,
  CreateVector2 = function(x, y) return { x = x, y = y } end,
  Distance = function(a, b)
    local dx, dy, dz = a.x - b.x, a.y - b.y, a.z - b.z
    return math.sqrt(dx * dx + dy * dy + dz * dz)
  end,
}
local BRAIN, FOE = 1, 0
local log = {}
SIM.reset(BENCH_SEED)
local ORBAT = { "tank", "tank", "ifv", "apc", "infantry", "recon", "sam_short", "sam_long", "arty", "plane", "heli", "fighter" }
local BOTS = { { uid = 3, team = 0 }, { uid = 4, team = 0 }, { uid = 5, team = 0 },
               { uid = 13, team = 1 }, { uid = 14, team = 1 }, { uid = 15, team = 1 } }
local function startLine(team) return (team == 0) and (cz - 2600) or (cz + 2600) end
local perBot = math.max(1, math.floor(BENCH_UNITS / 3 + 0.5))
local function spawnFor(b, wave, n)
  local sz = startLine(b.team)
  local ox = cx + ((b.uid % 3) - 1) * 1500
  for i = 1, n do
    local k = ORBAT[((i - 1) % #ORBAT) + 1]
    local x, z = ox + (((i - 1) % 12) - 6) * 70, sz + (wave * 3 + math.floor((i - 1) / 12)) * 110 * ((b.team == 0) and 1 or -1)
    if not SIM.passable(x, z, false) then x, z = ox, sz end
    local u = SIM.spawn(k, x, z, b.uid, b.team)
    if b.team == BRAIN then
      for _, m in ipairs({ "MoveTo", "MoveToFast", "FireMission", "Unload", "ReturnToBase", "StopAllCommands", "ResupplyAtDepot" }) do
        local f = u[m]
        u[m] = function(self, p)
          BENCH_ORDER(string.format("%.1f %d %s %s", SIM.t, self.UID, m, p and string.format("%.0f %.0f", p.x, p.z) or ""))
          return f(self, p)
        end
      end
    end
  end
end
for _, b in ipairs(BOTS) do spawnFor(b, 0, perBot) end
for _, o in ipairs({ { cx - 1800, cz }, { cx, cz }, { cx + 1800, cz }, { cx - 900, cz + 1400 }, { cx + 900, cz + 1400 },
                     { cx - 900, cz - 1400 }, { cx + 900, cz - 1400 } }) do SIM.addObjective(o[1], o[2]) end
SIM.players = {}
for _, b in ipairs(BOTS) do
  local bravo = b.team == 1
  SIM.players[#SIM.players + 1] = {
    UID = b.uid, TeamID = b.team, IsBot = bravo, TeamName = bravo and "Bravo team" or "Alpha team",
    PlayerName = (bravo and "Bravo Player " or "Alpha Player ") .. (b.uid % 10 - 2),
    GetMoney = function() return 4000 end, SetMoney = function() end, AddMoney = function() end,
  }
end
API = SIM.makeAPI(BRAIN, log)
local function baselineTick()
  for _, u in ipairs(SIM.units) do
    if u._alive and u._team == FOE and u._idle then
      local best, bd = nil, nil   -- MoonSharp 2.0: a bare "local x" can keep a stale stack value (seen here)
      for _, o in ipairs(SIM.objectives) do
        local dx, dz = o.Position.x - u._x, o.Position.z - u._z
        local d = dx * dx + dz * dz
        if bd == nil or d < bd then best, bd = o, d end
      end
      if best ~= nil then
        u:MoveTo({ x = best.Position.x + (u.UID % 7) * 45 - 150, y = 100, z = best.Position.z + (u.UID % 5) * 45 - 110 })
      end
    end
  end
end
-- the game calls AiTick every frame; 60 fps
local DT = 1.0 / 60.0
deltaTime = DT
local frames, total, worst, worstAt = 0, 0.0, 0.0, 0
local over = { [2] = 0, [8] = 0, [16] = 0 }
local times = {}
local cls = { head = { n = 0, t = 0, w = 0, o2 = 0 }, slice = { n = 0, t = 0, w = 0, o2 = 0 }, idle = { n = 0, t = 0, w = 0, o2 = 0 } }
local reinforceAt, simStep = 150, 0
local heldA, heldB = 0, 0
for step = 1, math.floor(BENCH_SECONDS / DT) do
  FA_PROF_ON = true
  local passBefore = BA and BA.faPass
  local a = FA_CLOCK()
  AiTick()
  local d = FA_CLOCK() - a
  FA_PROF_ON = false
  local kind = (BA and BA.faPass ~= passBefore) and "head" or ((BA and BA.faWork ~= nil or (BA and BA.faSlice == nil and d > 0.05)) and "slice" or "idle")
  local c = cls[kind]; c.n, c.t = c.n + 1, c.t + d; if d > c.w then c.w = d end; if d > 2 then c.o2 = c.o2 + 1 end
  frames, total = frames + 1, total + d
  if d > worst then worst, worstAt = d, SIM.t end
  for k in pairs(over) do if d > k then over[k] = over[k] + 1 end end
  if d > 0.05 then times[#times + 1] = d end
  -- the world moves at 5 Hz as in the toolkit's self-play (its combat model is tuned for that step)
  simStep = simStep + DT
  if simStep >= 0.2 - 1e-9 then
    baselineTick(); SIM.step(simStep); simStep = 0
    local s0, s1 = SIM.score(); heldA, heldB = heldA + s1, heldB + s0
  end
  if SIM.t >= reinforceAt then
    reinforceAt = reinforceAt + 150
    for _, b in ipairs(BOTS) do spawnFor(b, 1, perBot) end
  end
end
table.sort(times)
local function pct(p) if #times == 0 then return 0 end return times[math.max(1, math.floor(#times * p))] end
local nA = SIM.alive(BRAIN)
local nB = SIM.alive(FOE)
local errs = 0
for _, l in ipairs(log) do if l:find("ERROR") or l:find("error:") then errs = errs + 1 end end
print(string.format("bench: %d AI units at the start (%d per bot, 3 bots), %d s simulated, %d frames", perBot * 3, perBot, BENCH_SECONDS, frames))
print(string.format("  AiTick total %.0f ms = %.0f ms per simulated minute; worst frame %.1f ms at t=%.0f s", total, total / (BENCH_SECONDS / 60), worst, worstAt))
print(string.format("  heavy frames (>0.05 ms): %d, p50 %.2f ms, p90 %.2f ms, p99 %.2f ms; frames over 2 ms %d, over 8 ms %d, over 16 ms %d",
  #times, pct(0.5), pct(0.9), pct(0.99), over[2], over[8], over[16]))
print(string.format("  outcome: brain units alive %d, baseline %d; kills %d vs %d; objective-seconds %.0f vs %.0f; orders brain %d; log lines %d, error lines %d", nA, nB, SIM.stats.kills[BRAIN], SIM.stats.kills[FOE], heldA * 0.2, heldB * 0.2, SIM.orders[BRAIN], #log, errs))
for _, k in ipairs({ "head", "slice" }) do local c = cls[k]; print(string.format("  %s frames: %d, total %.0f ms, worst %.1f ms, over 2 ms %d", k, c.n, c.t, c.w, c.o2)) end
if BA and BA.stats then print(string.format("  overruns %s, died since census %s", tostring(BA.stats.faOverruns or 0), tostring(BA.stats.faGone or 0))) end
if FA_PROF_REPORT then FA_PROF_REPORT() end
local shown = 0
for i = 1, #log do if shown < 4 and (log[i]:find("ERROR") or log[i]:find("error:")) then shown = shown + 1; print("  ERR: " .. log[i]:sub(1, 200)) end end
