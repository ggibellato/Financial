import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { beforeEach, test } from 'node:test';
import vm from 'node:vm';
import { gunzipSync, gzipSync } from 'node:zlib';

const SCRIPT = readFileSync(new URL('./backup.gs', import.meta.url), 'utf8');
const DAY = 24 * 60 * 60 * 1000;
const START = Date.parse('2027-01-10T03:12:00Z');
const NAMES = ['data-investment.json.gz', 'data-cashflow.json.gz', 'data-fx-rates.json.gz'];
const CASHFLOW = 'data-cashflow.json.gz';

let drive;

const zip = value => [...gzipSync(JSON.stringify(value))];
const incompressible = length =>
  Array.from({ length }, (_, i) => ((i * 2654435761) >>> 0).toString(36));

function iterate(items) {
  let next = 0;
  return { hasNext: () => next < items.length, next: () => items[next++] };
}

function createDrive() {
  const state = { now: START, files: [], folders: [], mails: [], triggers: [], properties: {}, truncateSaves: false };

  state.addFile = (name, bytes, folder = null) => {
    const file = {
      id: `file-${state.files.length}`, name, bytes, folder, created: state.now, trashed: false,
      getId: () => file.id,
      getName: () => file.name,
      setName: value => { file.name = value; },
      getSize: () => file.bytes.length,
      getBlob: () => ({ getBytes: () => file.bytes }),
      getDateCreated: () => new Date(file.created),
      isTrashed: () => file.trashed,
      setTrashed: value => { file.trashed = value; },
    };
    state.files.push(file);
    return file;
  };

  const addFolder = name => {
    const folder = {
      name, trashed: false, access: 'PRIVATE', editors: [], viewers: [],
      getId: () => name,
      getUrl: () => `https://drive.test/${name}`,
      isTrashed: () => folder.trashed,
      getSharingAccess: () => folder.access,
      getEditors: () => folder.editors,
      getViewers: () => folder.viewers,
      getFiles: () => iterate(state.files.filter(file => file.folder === folder)),
      createFile: blob => state.addFile(blob.name, state.truncateSaves ? blob.bytes.slice(1) : blob.bytes, folder),
    };
    state.folders.push(folder);
    return folder;
  };

  class FakeDate extends Date {
    constructor(...args) { super(...(args.length ? args : [state.now])); }
  }

  const context = vm.createContext({
    Date: FakeDate,
    console: { log: () => {} },
    PropertiesService: {
      getScriptProperties: () => ({
        getProperty: key => state.properties[key] ?? null,
        setProperty: (key, value) => { state.properties[key] = value; },
      }),
    },
    DriveApp: {
      Access: { PRIVATE: 'PRIVATE' },
      createFolder: addFolder,
      getFolderById: id => state.folders.find(folder => folder.getId() === id),
      getFileById: id => {
        const file = state.files.find(candidate => candidate.id === id);
        if (!file) throw new Error('No item with the given ID could be found.');
        return file;
      },
      getFilesByName: name => iterate(state.files.filter(file => file.name === name)),
    },
    Utilities: {
      newBlob: (bytes, contentType, name) => ({ bytes, contentType, name }),
      ungzip: blob => {
        assert.equal(blob.contentType, 'application/x-gzip');
        return { getDataAsString: () => gunzipSync(Buffer.from(blob.bytes)).toString('utf8') };
      },
      formatDate: date => date.toISOString().slice(0, 16).replace('T', '_').replace(':', ''),
    },
    Session: { getEffectiveUser: () => ({ getEmail: () => 'owner@example.test' }) },
    MailApp: { sendEmail: (to, subject, body) => state.mails.push({ to, subject, body }) },
    ScriptApp: {
      getProjectTriggers: () => [...state.triggers],
      deleteTrigger: trigger => { state.triggers = state.triggers.filter(item => item !== trigger); },
      newTrigger: handler => {
        const trigger = { getHandlerFunction: () => handler };
        const builder = {
          timeBased: () => builder,
          inTimezone: zone => { trigger.zone = zone; return builder; },
          everyDays: days => { trigger.days = days; return builder; },
          atHour: hour => { trigger.hour = hour; return builder; },
          create: () => { state.triggers.push(trigger); },
        };
        return builder;
      },
    },
  });
  vm.runInContext(SCRIPT, context);

  state.setUp = () => context.setUp();
  state.runAfterDays = days => { state.now += days * DAY; context.backUpDataFiles(); };
  state.original = name => state.files.find(file => file.id === state.properties[name]);
  state.copies = name => state.files
    .filter(file => file.folder && !file.trashed && file.name.startsWith(name.replace('.json.gz', '_')));
  return state;
}

beforeEach(() => {
  drive = createDrive();
  NAMES.forEach(name => drive.addFile(name, zip({ rows: incompressible(500) })));
});

test('setUp copies each file at once, under a dated name and with the same content', () => {
  drive.setUp();

  assert.deepEqual(
    drive.files.filter(file => file.folder).map(file => file.name),
    ['data-investment_2027-01-10_0312.json.gz', 'data-cashflow_2027-01-10_0312.json.gz', 'data-fx-rates_2027-01-10_0312.json.gz']);
  assert.deepEqual(drive.copies(CASHFLOW)[0].bytes, drive.original(CASHFLOW).bytes);
  assert.equal(drive.mails.length, 0);
});

test('setUp run twice keeps one folder and one daily trigger', () => {
  drive.setUp();
  drive.setUp();

  assert.equal(drive.folders.length, 1);
  assert.equal(drive.triggers.length, 1);
  assert.deepEqual([drive.triggers[0].zone, drive.triggers[0].days, drive.triggers[0].hour], ['Europe/London', 1, 3]);
});

test('setUp stops when two files have the same name', () => {
  drive.addFile(CASHFLOW, zip({ fake: true }));

  assert.throws(() => drive.setUp(), /Expected one file named data-cashflow.json.gz in Drive, found 2/);
  assert.equal(drive.triggers.length, 0);
});

test('copies up to 30 days old stay and older ones go to the trash', () => {
  drive.setUp();
  for (let day = 0; day < 40; day++) drive.runAfterDays(1);

  const copies = drive.copies(CASHFLOW);
  assert.equal(copies.length, 31);
  assert.equal(copies[0].name, 'data-cashflow_2027-01-20_0312.json.gz');
  assert.equal(drive.mails.length, 0);
});

test('other files in the backup folder are never deleted', () => {
  drive.setUp();
  const note = drive.addFile('data-cashflow_before-migration.json.gz', zip({ kept: true }), drive.folders[0]);
  drive.runAfterDays(90);

  assert.equal(note.trashed, false);
});

for (const [attack, damage, reason] of [
  ['emptied', file => { file.bytes = []; }, /empty or cannot be read/],
  ['filled with garbage', file => { file.bytes = file.bytes.map(() => 7); }, /empty or cannot be read/],
  ['replaced with an empty document', file => { file.bytes = zip({}); }, /empty or cannot be read/],
  ['cut to a few rows', file => { file.bytes = zip({ rows: incompressible(50) }); }, /shrank from \d+ to \d+ bytes/],
  ['renamed', file => { file.name = 'old.json.gz'; }, /renamed to "old.json.gz"/],
  ['put in the trash', file => { file.trashed = true; }, /in the trash/],
]) {
  test(`a file ${attack} is marked, reported and never pushes out good copies`, () => {
    drive.setUp();
    damage(drive.original(CASHFLOW));
    for (let day = 0; day < 60; day++) drive.runAfterDays(1);

    const names = drive.copies(CASHFLOW).map(copy => copy.name);
    assert.equal(names[0], 'data-cashflow_2027-01-10_0312.json.gz');
    assert.equal(names.length, 61);
    assert.ok(names.slice(1).every(name => name.endsWith('_SUSPECT.json.gz')));
    assert.equal(drive.mails.length, 60);
    assert.equal(drive.mails[0].to, 'owner@example.test');
    assert.match(drive.mails[0].body, reason);
    assert.equal(drive.copies('data-investment.json.gz').length, 31);
  });
}

test('a file deleted for good is reported and the others are still copied', () => {
  drive.setUp();
  drive.files = drive.files.filter(file => file !== drive.original(CASHFLOW));
  drive.runAfterDays(1);

  assert.match(drive.mails[0].body, /data-cashflow.json.gz: not backed up/);
  assert.equal(drive.copies('data-fx-rates.json.gz').length, 2);
});

test('renaming a suspect copy without the mark accepts the smaller size', () => {
  drive.setUp();
  drive.original(CASHFLOW).bytes = zip({ rows: incompressible(50) });
  drive.runAfterDays(1);
  const suspect = drive.copies(CASHFLOW)[1];
  suspect.name = suspect.name.replace('_SUSPECT', '');
  drive.runAfterDays(1);

  assert.equal(drive.mails.length, 1);
  assert.equal(drive.copies(CASHFLOW)[2].name, 'data-cashflow_2027-01-12_0312.json.gz');
});

test('an incomplete save is reported and deletes nothing', () => {
  drive.setUp();
  drive.truncateSaves = true;
  drive.runAfterDays(31);

  assert.match(drive.mails[0].body, /The saved copy is incomplete/);
  assert.equal(drive.copies(CASHFLOW)[0].trashed, false);
  assert.match(drive.copies(CASHFLOW)[1].name, /_SUSPECT\.json\.gz$/);
});

for (const [case_, change, message] of [
  ['shared with an editor', folder => folder.editors.push('someone'), /folder is shared/],
  ['shared with a viewer', folder => folder.viewers.push('someone'), /folder is shared/],
  ['open to anyone with the link', folder => { folder.access = 'ANYONE_WITH_LINK'; }, /folder is shared/],
  ['in the trash', folder => { folder.trashed = true; }, /folder is in the trash/],
]) {
  test(`a backup folder ${case_} is reported`, () => {
    drive.setUp();
    change(drive.folders[0]);
    drive.runAfterDays(1);

    assert.match(drive.mails[0].body, message);
  });
}
