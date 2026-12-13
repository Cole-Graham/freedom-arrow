"""Write the shipping PvE AI Lua chunk (pve.ai_code) for the bench.
Usage: make_chunk.py SCENE OUT.lua [--profile]   (SCENE = a pve_terrain name, e.g. Airport)
--profile appends timers around the chunk's top-level functions and the module tables' functions (inclusive and exclusive ms,
calls); bench.lua prints them. Profiling adds its own overhead: use it for the ranking, and a run without it for the timing."""
import re,sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[2]/'maps/scenarios'))
import pve
code=pve.ai_code(sys.argv[1])
TINY={'safe','alive','V','dist','dist2','count','idx','say','objKey','rnd','clamp','lerp','sq','len2','tbl'}
if '--profile' in sys.argv:
    names=[n for n in dict.fromkeys(re.findall(r'^local function ([A-Za-z_]\w*)\s*\(',code,re.M)) if n not in TINY]
    code+='''
-- ---- bench profiler (make_chunk.py --profile) ----
do
  local clk, stack, stat = FA_CLOCK, {}, {}
  local function wrap(name, f)
    if type(f) ~= "function" then return f end
    return function(...)
      if not FA_PROF_ON then return f(...) end
      local s = stat[name]; if s == nil then s = { 0, 0, 0 }; stat[name] = s end
      stack[#stack + 1] = 0
      local t0 = clk()
      local r = table.pack(f(...))
      local dt = clk() - t0
      local child = stack[#stack]; stack[#stack] = nil
      if #stack > 0 then stack[#stack] = stack[#stack] + dt end
      s[1], s[2], s[3] = s[1] + dt, s[2] + dt - child, s[3] + 1
      return table.unpack(r, 1, r.n)
    end
  end
'''+''.join(f'  {n} = wrap("{n}", {n})\n' for n in names)+'''  for _, mod in ipairs({ "BA_FIELD", "BA_MIND", "BA_ROLE", "BA_TAC", "BA_DOCTRINE" }) do
    local t = _G[mod]
    if type(t) == "table" then
      local keys = {}
      for k, v in pairs(t) do if type(v) == "function" then keys[#keys + 1] = k end end
      for _, k in ipairs(keys) do t[k] = wrap(mod .. "." .. k, t[k]) end
    end
  end
  function FA_PROF_REPORT()
    local rows = {}
    local tot = 0
    for k, s in pairs(stat) do rows[#rows + 1] = { k, s[1], s[2], s[3] }; tot = tot + s[2] end
    table.sort(rows, function(a, b) return a[3] > b[3] end)
    print(string.format("  profile (exclusive ms, share of all profiled time %.0f ms):", tot))
    for i = 1, math.min(18, #rows) do
      local r = rows[i]
      print(string.format("    %-34s excl %7.0f ms %5.1f %%  incl %7.0f ms  calls %d", r[1], r[3], 100 * r[3] / tot, r[2], r[4]))
    end
  end
end
'''
Path(sys.argv[2]).write_text(code,encoding='utf-8');print('chunk',sys.argv[2],len(code),'chars')
