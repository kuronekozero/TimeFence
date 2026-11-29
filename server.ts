import express from 'express';
import fs from 'fs';
import os from 'os';
import path from 'path';
import crypto from 'crypto';
import { spawn } from 'child_process';
import { createServer as createViteServer } from 'vite';
import { buildSeedDailyHistory } from './src/data/initialState';

const PORT = 3000;
const HOST = '0.0.0.0';

function getTodayIso(): string {
  const d = new Date();
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}

function getMondayOfWeek(date: Date): Date {
  const d = new Date(date);
  d.setHours(0, 0, 0, 0);
  const day = d.getDay();
  const diff = day === 0 ? -6 : 1 - day;
  d.setDate(d.getDate() + diff);
  return d;
}

function formatDateIso(d: Date): string {
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}

// Seed initial state cleanly from the repository's existing JSON data if present
function buildInitialState() {
  const blockedNames = new Set([
    'TimeFence.exe',
    'TimeFence.WinUI.exe',
    'TimeFence.Watchdog.exe',
    'python.exe',
    'pythonw.exe',
    'python3.exe',
    'python3w.exe',
    'UI.py',
    'Activity Blocker.exe',
    'activity_blocker.exe',
    'activity-blocker.exe',
    'UI.exe',
    'main.exe',
  ]);

  let appUsage: Record<string, { total_seconds: number; last_used: number }> = {
    'msedge.exe': { total_seconds: 0, last_used: Date.now() / 1000 - 120 },
    'firefox.exe': { total_seconds: 0, last_used: Date.now() / 1000 - 240 },
    'Telegram.exe': { total_seconds: 0, last_used: Date.now() / 1000 - 360 },
    'Discord.exe': { total_seconds: 0, last_used: Date.now() / 1000 - 480 },
    'Code.exe': { total_seconds: 0, last_used: Date.now() / 1000 - 600 },
    'Cursor.exe': { total_seconds: 0, last_used: Date.now() / 1000 - 720 },
    'Obsidian.exe': { total_seconds: 0, last_used: Date.now() / 1000 - 840 },
    'YouTube Music.exe': { total_seconds: 0, last_used: Date.now() / 1000 - 960 },
    'steamwebhelper.exe': { total_seconds: 0, last_used: Date.now() / 1000 - 1080 },
    'anki.exe': { total_seconds: 0, last_used: Date.now() / 1000 - 1200 },
  };

  try {
    const usagePath = path.resolve(process.cwd(), 'usage_data.json');
    if (fs.existsSync(usagePath)) {
      const raw = JSON.parse(fs.readFileSync(usagePath, 'utf-8'));
      if (raw && typeof raw.usage === 'object') {
        const filtered: Record<string, { total_seconds: number; last_used: number }> = {};
        for (const [k, v] of Object.entries(raw.usage)) {
          if (!blockedNames.has(k) && v && typeof v === 'object') {
            const entry = v as { total_seconds?: number; last_used?: number };
            filtered[k] = {
              total_seconds: Number(entry.total_seconds || 0),
              last_used: Number(entry.last_used || 0),
            };
          }
        }
        if (Object.keys(filtered).length > 0) {
          appUsage = filtered;
        }
      }
    }
  } catch {
    // Use default appUsage
  }

  const timer1Id = '934f660a-9ab7-4ebb-9801-a68c1a0d7419';
  const timer2Id = '07f98cfd-7847-48f7-ae39-e26f8e42396a';
  const timer3Id = '8b72b04a-98bd-4cba-b10a-759704d515d0';

  const monday = getMondayOfWeek(new Date());
  const tuesday = new Date(monday);
  tuesday.setDate(monday.getDate() + 1);
  const wednesday = new Date(monday);
  wednesday.setDate(monday.getDate() + 2);
  const friday = new Date(monday);
  friday.setDate(monday.getDate() + 4);
  const saturday = new Date(monday);
  saturday.setDate(monday.getDate() + 5);
  const recurringGroupId = 'rec-discord-morning';

  const sampleSchedules = [
    {
      id: 'sched-steam-mon',
      app_names: ['Steam.exe'],
      date: formatDateIso(monday),
      start_time: '17:00',
      end_time: '19:00',
      is_recurring: false,
      color: '#356FE3',
      rule_mode: 'full_block',
      time_limit_seconds: 0,
    },
    {
      id: 'sched-discord-tue',
      app_names: ['Discord.exe'],
      date: formatDateIso(tuesday),
      start_time: '18:00',
      end_time: '19:00',
      is_recurring: true,
      recurring_group_id: recurringGroupId,
      color: '#8064D9',
      rule_mode: 'full_block',
      time_limit_seconds: 0,
    },
    {
      id: 'sched-games-wed',
      app_names: ['Games'],
      date: formatDateIso(wednesday),
      start_time: '16:00',
      end_time: '18:00',
      is_recurring: false,
      color: '#16865C',
      rule_mode: 'time_limit',
      time_limit_seconds: 1800,
    },
    {
      id: 'sched-steam-fri',
      app_names: ['Steam.exe'],
      date: formatDateIso(friday),
      start_time: '18:00',
      end_time: '20:00',
      is_recurring: false,
      color: '#356FE3',
      rule_mode: 'full_block',
      time_limit_seconds: 0,
    },
    {
      id: 'sched-browser-sat',
      app_names: ['chrome.exe'],
      date: formatDateIso(saturday),
      start_time: '12:00',
      end_time: '14:00',
      is_recurring: false,
      color: '#64748B',
      rule_mode: 'full_block',
      time_limit_seconds: 0,
    },
  ];

  const mergedAppUsage: Record<string, { total_seconds: number; last_used: number }> = {
    'Steam.exe': { total_seconds: 5040, last_used: Date.now() / 1000 - 45 },
    'Discord.exe': { total_seconds: 1920, last_used: Date.now() / 1000 - 90 },
    'chrome.exe': { total_seconds: 1080, last_used: Date.now() / 1000 - 140 },
    ...appUsage,
  };

  return {
    timers: {
      [timer1Id]: {
        id: timer1Id,
        app: 'Steam.exe',
        limit: 7200,
        usage_offset: 0,
        name: 'Steam tracker [kw:community+3]',
        schedule_type: 'every_day',
        active_days: [0, 1, 2, 3, 4, 5, 6],
        specific_date: null,
      },
      [timer2Id]: {
        id: timer2Id,
        app: 'Discord.exe',
        limit: 3600,
        usage_offset: 0,
        name: 'Discord tracker',
        schedule_type: 'days_of_week',
        active_days: [0, 1, 2, 3, 4],
        specific_date: null,
      },
      [timer3Id]: {
        id: timer3Id,
        app: 'chrome.exe',
        limit: 2700,
        usage_offset: 0,
        name: 'Chrome tracker [kw:reddit]',
        schedule_type: 'every_day',
        active_days: [0, 1, 2, 3, 4, 5, 6],
        specific_date: null,
      },
    } as Record<string, { id: string; app: string; limit: number; usage_offset: number; name: string; schedule_type?: string; active_days?: number[]; specific_date?: string | null }>,
    timerUsage: {
      [timer1Id]: { total_seconds: 5040, last_update: Date.now() / 1000 },
      [timer2Id]: { total_seconds: 1920, last_update: Date.now() / 1000 },
      [timer3Id]: { total_seconds: 1080, last_update: Date.now() / 1000 },
    } as Record<string, { total_seconds: number; last_update: number }>,
    appUsage: mergedAppUsage,
    dailyHistory: buildSeedDailyHistory(),
    blockedForToday: {} as Record<string, string>,
    scheduleLimitUsage: {} as Record<string, { date: string; seconds_used: number }>,
    keywordConfigs: {
      apps: {},
      timers: {
        [timer1Id]: {
          keywords: ['community', 'chat', 'store', 'forum'],
          case_sensitive: false,
          block_mode: 'full_app',
          enabled: true,
          reverse_keywords: false,
        },
        [timer2Id]: {
          keywords: [],
          case_sensitive: false,
          block_mode: 'full_app',
          enabled: false,
          reverse_keywords: false,
        },
        [timer3Id]: {
          keywords: ['reddit'],
          case_sensitive: false,
          block_mode: 'keyword_only',
          enabled: true,
          reverse_keywords: false,
        },
      },
    },
    backgroundConfigs: {
      apps: {},
      timers: {
        [timer1Id]: { enabled: false },
        [timer2Id]: { enabled: false },
        [timer3Id]: { enabled: false },
      },
    },
    schedules: sampleSchedules,
    settings: {
      afk_enabled: true,
      afk_timeout: 60,
      daily_reset_enabled: true,
      daily_reset_hour: 0,
      daily_reset_minute: 0,
      password_enabled: false,
      hashed_password: null as string | null,
      notifications_enabled: true,
      warning_widget_enabled: true,
      notification_times: [5],
      sound_enabled: true,
      dark_mode_enabled: false,
      delay_enabled: false,
      delay_duration: 60,
      language: 'en',
      include_previous_usage: true,
      autostart_enabled: false,
      background_run_enabled: true,
      watchdog_enabled: true,
    },
    activityLog: [
      {
        id: 'init-1',
        timestamp: '10:32:14',
        message: 'Steam reached 70% of its daily limit',
        status: 'warning',
      },
      {
        id: 'init-2',
        timestamp: '10:16:08',
        message: 'Discord monitoring started',
        status: 'monitoring',
      },
      {
        id: 'init-3',
        timestamp: '09:58:42',
        message: 'Chrome daily limit updated to 45 minutes',
        status: 'settings',
      },
      {
        id: 'init-4',
        timestamp: '09:42:01',
        message: 'TimeFence started successfully',
        status: 'system',
      },
      {
        id: 'init-5',
        timestamp: '09:41:55',
        message: 'Protection service connected',
        status: 'active',
      },
    ],
  };
}

let appState = buildInitialState();

async function startServer() {
  const app = express();
  app.use(express.json({ limit: '2mb' }));

  // Health check
  app.get('/api/health', (_req, res) => {
    res.json({ ok: true, version: '1.0.0', date: getTodayIso() });
  });

  // Get full application state
  app.get('/api/state', (_req, res) => {
    res.json(appState);
  });

  // Sync full or partial state from client
  app.put('/api/state', (req, res) => {
    const body = req.body;
    if (body && typeof body === 'object') {
      appState = {
        ...appState,
        ...body,
        settings: {
          ...appState.settings,
          ...(body.settings || {}),
        },
      };
    }
    res.json({ ok: true, state: appState });
  });

  // Verify password endpoint
  app.post('/api/auth/verify', (req, res) => {
    const { password } = req.body || {};
    if (!appState.settings.password_enabled || !appState.settings.hashed_password) {
      return res.json({ valid: true });
    }
    if (typeof password !== 'string') {
      return res.json({ valid: false });
    }
    const hashed = crypto.createHash('sha256').update(password).digest('hex');
    return res.json({ valid: hashed === appState.settings.hashed_password });
  });

  // Reset daily usage
  app.post('/api/reset-daily', (_req, res) => {
    const now = Date.now() / 1000;
    for (const key of Object.keys(appState.appUsage)) {
      appState.appUsage[key].total_seconds = 0;
    }
    for (const key of Object.keys(appState.timerUsage)) {
      appState.timerUsage[key] = { total_seconds: 0, last_update: now };
    }
    for (const key of Object.keys(appState.timers)) {
      (appState.timers as Record<string, { usage_offset: number }>)[key].usage_offset = 0;
    }
    appState.blockedForToday = {};
    res.json({ ok: true, state: appState });
  });

  // Diagnostic logs endpoints
  app.get('/api/logs', (_req, res) => {
    const directory = ensureLogsDirectory();
    const files = listDiagnosticLogFiles(directory);
    res.json({ ok: true, directory, files });
  });

  app.post('/api/logs/open', (_req, res) => {
    const directory = ensureLogsDirectory();
    writeDiagnosticLog('INFO', 'Settings', 'Diagnostic logs folder accessed');
    const opened = tryOpenDirectoryInOs(directory);
    const files = listDiagnosticLogFiles(directory);
    res.json({ ok: true, opened, directory, files });
  });

  const isProd = process.env.NODE_ENV === 'production';

  if (!isProd) {
    const vite = await createViteServer({
      server: { middlewareMode: true },
      appType: 'spa',
    });
    app.use(vite.middlewares);
  } else {
    const distDir = path.resolve(process.cwd(), 'dist');
    app.use(express.static(distDir));
    app.get('*', (_req, res) => {
      res.sendFile(path.join(distDir, 'index.html'));
    });
  }

  app.listen(PORT, HOST, () => {
    writeDiagnosticLog('INFO', 'Server', `TimeFence server listening on http://${HOST}:${PORT}`);
    console.log(`TimeFence server listening on http://${HOST}:${PORT}`);
  });
}

function resolveLogsDirectory(): string {
  if (process.platform === 'win32') {
    const localAppData = process.env.LOCALAPPDATA || path.join(os.homedir(), 'AppData', 'Local');
    return path.join(localAppData, 'TimeFence', 'logs');
  }
  return path.join(os.homedir(), '.local', 'share', 'TimeFence', 'logs');
}

function ensureLogsDirectory(): string {
  const dir = resolveLogsDirectory();
  fs.mkdirSync(dir, { recursive: true });
  return dir;
}

function writeDiagnosticLog(
  level: 'INFO' | 'WARN' | 'ERROR' | 'CRASH',
  source: string,
  message: string,
  err?: unknown
): void {
  try {
    const dir = ensureLogsDirectory();
    const now = new Date();
    const dateStamp = getTodayIso();
    const timeStamp = `${dateStamp} ${now.toTimeString().slice(0, 8)}.${String(now.getMilliseconds()).padStart(3, '0')}`;
    let payload = `[${timeStamp}] [${level}] [${source}] ${message}\n`;
    if (err instanceof Error) {
      payload += `  Exception: ${err.name}: ${err.message}\n${err.stack ? err.stack + '\n' : ''}`;
    } else if (err !== undefined) {
      payload += `  Detail: ${String(err)}\n`;
    }
    fs.appendFileSync(path.join(dir, `timefence-${dateStamp}.log`), payload, 'utf8');
    if (level === 'CRASH') {
      fs.writeFileSync(path.join(dir, 'crash-latest.log'), payload, 'utf8');
    }
  } catch {
    // Logging must never crash the server
  }
}

function listDiagnosticLogFiles(dir: string) {
  try {
    const entries = fs.readdirSync(dir, { withFileTypes: true });
    return entries
      .filter((e) => e.isFile() && e.name.endsWith('.log'))
      .map((e) => {
        const fullPath = path.join(dir, e.name);
        const stat = fs.statSync(fullPath);
        const raw = fs.readFileSync(fullPath, 'utf8');
        const content = raw.length > 64000 ? raw.slice(-64000) : raw;
        return {
          name: e.name,
          size: stat.size,
          updatedAt: stat.mtime.toISOString(),
          isCrash: e.name === 'crash-latest.log',
          content,
        };
      })
      .sort((a, b) => {
        if (a.isCrash !== b.isCrash) return a.isCrash ? -1 : 1;
        return b.updatedAt.localeCompare(a.updatedAt);
      });
  } catch {
    return [];
  }
}

function tryOpenDirectoryInOs(dir: string): boolean {
  try {
    if (process.platform === 'win32') {
      const child = spawn('explorer.exe', [dir], { detached: true, stdio: 'ignore' });
      child.unref();
      return true;
    }
    if (process.platform === 'darwin') {
      const child = spawn('open', [dir], { detached: true, stdio: 'ignore' });
      child.unref();
      return true;
    }
    if (process.env.DISPLAY || process.env.WAYLAND_DISPLAY) {
      const child = spawn('xdg-open', [dir], { detached: true, stdio: 'ignore' });
      child.unref();
      return true;
    }
    return false;
  } catch {
    return false;
  }
}

startServer().catch((err) => {
  writeDiagnosticLog('CRASH', 'Server', 'Failed to start server', err);
  console.error('Failed to start server:', err);
  process.exit(1);
});
