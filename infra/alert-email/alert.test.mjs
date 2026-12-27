import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { beforeEach, test } from 'node:test';
import vm from 'node:vm';

const SCRIPT = readFileSync(new URL('./alert.gs', import.meta.url), 'utf8');
const OWNER = 'owner@example.test';
const TOKEN = 'uuid-1uuid-2';
const DAY = 24 * 60 * 60 * 1000;
const START = Date.parse('2027-01-10T09:00:00Z');

let google;

function createGoogle() {
  const state = { day: '2027-01-10', now: START, mails: [], logs: [], properties: {}, uuids: 0, locked: false, mailFails: false, allowed: true };
  const log = text => state.logs.push(text);
  const context = vm.createContext({
    console: { log, warn: log },
    Date: class extends Date {
      constructor() { super(state.now); }
      static now() { return state.now; }
    },
    ContentService: { createTextOutput: text => ({ text }) },
    LockService: {
      getScriptLock: () => ({
        waitLock: () => { state.locked = true; },
        releaseLock: () => { state.locked = false; },
      }),
    },
    MailApp: {
      sendEmail: (to, subject, body) => {
        if (state.mailFails) throw new Error('Mail is down');
        state.mails.push({ to, subject, body });
      },
    },
    PropertiesService: {
      getScriptProperties: () => ({
        getProperty: key => state.properties[key] ?? null,
        setProperty: (key, value) => { state.properties[key] = value; },
      }),
    },
    ScriptApp: {
      AuthMode: { FULL: 'FULL' },
      requireAllScopes: () => {
        if (!state.allowed) throw new Error('Permission is missing');
      },
    },
    Session: { getEffectiveUser: () => ({ getEmail: () => OWNER }) },
    Utilities: { formatDate: () => state.day, getUuid: () => `uuid-${++state.uuids}` },
  });
  vm.runInContext(SCRIPT, context);
  state.setUp = () => context.setUp();
  state.postText = contents => context.doPost({ postData: { contents } });
  state.post = message => state.postText(JSON.stringify(message));
  return state;
}

const proof = changes => alert({ name: 'Alerts are working', ...changes });
const alert = changes => ({ token: TOKEN, status: 'firing', name: 'App is down', ...changes });

beforeEach(() => {
  google = createGoogle();
  google.setUp();
  google.mails.length = 0;
});

test('setUp shows the new token and sends a test email to the owner', () => {
  google = createGoogle();
  google.setUp();

  assert.equal(google.properties.token, TOKEN);
  assert.match(google.logs.at(-1), new RegExp(TOKEN));
  assert.deepEqual(google.mails.map(mail => mail.to), [OWNER]);
});

test('setUp keeps the old token when a permission is missing', () => {
  google.allowed = false;

  assert.throws(() => google.setUp(), /Permission is missing/);
  assert.equal(google.properties.token, TOKEN);
});

test('setUp shows the new token even when the test email fails', () => {
  google.mailFails = true;

  assert.throws(() => google.setUp(), /Mail is down/);
  assert.notEqual(google.properties.token, TOKEN);
  assert.match(google.logs.at(-1), new RegExp(google.properties.token));
});

test('an alert is emailed to the owner only', () => {
  google.post(alert({ to: 'stranger@example.test' }));

  assert.deepEqual(google.mails, [
    { to: OWNER, subject: 'Financial alert: App is down', body: 'Open Grafana to see what to do.' },
  ]);
});

test('an alert that ended says so', () => {
  google.post(alert({ status: 'resolved' }));

  assert.equal(google.mails[0].subject, 'Financial solved: App is down');
});

test('a wrong or missing token sends nothing', () => {
  google.post(alert({ token: 'wrong' }));
  google.post(alert({ token: undefined }));

  assert.equal(google.mails.length, 0);
});

test('an empty token is refused when setUp never ran', () => {
  google = createGoogle();

  google.post(alert({ token: null }));

  assert.equal(google.mails.length, 0);
});

test('a message that is not an alert sends nothing', () => {
  google.postText('not json');
  google.postText('null');

  assert.equal(google.mails.length, 0);
});

test('a very long name is cut', () => {
  google.post(alert({ name: 'x'.repeat(5000) }));

  assert.equal(google.mails[0].subject, `Financial alert: ${'x'.repeat(100)}`);
});

test('line breaks and control characters in a name become spaces', () => {
  google.post(alert({ name: 'App is down\r\nBcc: stranger@example.test\u2028To:\tother' }));

  assert.equal(google.mails[0].subject, 'Financial alert: App is down Bcc: stranger@example.test To: other');
});

test('the twentieth email of the day is the last and says so', () => {
  for (let i = 0; i < 25; i++) google.post(alert());

  assert.equal(google.mails.length, 20);
  assert.doesNotMatch(google.mails[18].body, /daily limit/);
  assert.match(google.mails[19].body, /daily limit/);
});

test('refused messages do not use up the daily limit', () => {
  for (let i = 0; i < 25; i++) google.post(alert({ token: 'wrong' }));
  google.post(alert());

  assert.equal(google.mails.length, 1);
});

test('the daily limit starts again the next day', () => {
  for (let i = 0; i < 20; i++) google.post(alert());
  google.day = '2027-01-11';
  google.post(alert());

  assert.equal(google.mails.length, 21);
});

test('a failed email frees the lock and is not counted', () => {
  google.mailFails = true;
  assert.throws(() => google.post(alert()), /Mail is down/);

  assert.equal(google.locked, false);
  assert.equal(google.properties.sentToday, undefined);
});

test('the proof that alerts work is emailed at most once every 7 days', () => {
  for (const day of [0, 1, 6.9, 7, 8, 13.9, 14]) {
    google.now = START + day * DAY;
    google.post(proof());
  }

  assert.deepEqual(google.mails.map(mail => mail.subject), Array(3).fill('Financial alerts are working'));
});

test('the proof never says that it is solved', () => {
  google.post(proof({ status: 'resolved' }));

  assert.equal(google.mails.length, 0);
});

test('other alerts are sent while the proof waits', () => {
  google.post(proof());
  google.post(alert());

  assert.equal(google.mails[1].subject, 'Financial alert: App is down');
});

test('a proof that could not be sent is tried again', () => {
  google.mailFails = true;
  assert.throws(() => google.post(proof()), /Mail is down/);
  google.mailFails = false;
  google.post(proof());

  assert.equal(google.mails.length, 1);
});

test('a proof stopped by the daily limit is sent the next day', () => {
  for (let i = 0; i < 20; i++) google.post(alert());
  google.post(proof());
  assert.equal(google.mails.length, 20);

  google.day = '2027-01-11';
  google.now += DAY;
  google.post(proof());
  assert.equal(google.mails.length, 21);
});
