const DATA_FILES = ['data-investment.json.gz', 'data-cashflow.json.gz', 'data-fx-rates.json.gz'];
const BACKUP_FOLDER_NAME = 'Financial Backups';
const FOLDER_ID_KEY = 'backupFolderId';
const TIME_ZONE = 'Europe/London';
const RUN_AT_HOUR = 3;
const KEEP_DAYS = 30;
const SMALLEST_NORMAL_SIZE_RATIO = 0.8;
const EXTENSION = '.json.gz';
const SUSPECT_MARK = '_SUSPECT';
const MILLISECONDS_PER_DAY = 24 * 60 * 60 * 1000;

function setUp() {
  const properties = PropertiesService.getScriptProperties();
  DATA_FILES.forEach(name => properties.setProperty(name, findOnlyFile(name).getId()));

  if (!properties.getProperty(FOLDER_ID_KEY)) {
    properties.setProperty(FOLDER_ID_KEY, DriveApp.createFolder(BACKUP_FOLDER_NAME).getId());
  }

  scheduleDailyBackup();
  backUpDataFiles();
}

function backUpDataFiles() {
  const properties = PropertiesService.getScriptProperties();
  const folder = DriveApp.getFolderById(properties.getProperty(FOLDER_ID_KEY));
  const now = new Date();
  const problems = [];

  if (folder.isTrashed()) {
    problems.push('The backup folder is in the trash. Restore it.');
  }
  if (isShared(folder)) {
    problems.push('The backup folder is shared. Remove everyone except yourself.');
  }

  DATA_FILES.forEach(name => {
    try {
      const problem = backUpFile(name, properties.getProperty(name), folder, now);
      if (problem) {
        problems.push(`${name}: ${problem}`);
      }
    } catch (error) {
      problems.push(`${name}: not backed up. ${error.message}`);
    }
  });

  if (problems.length > 0) {
    sendWarning(problems, folder);
  }
  console.log(problems.length > 0 ? problems.join('\n') : 'All files backed up.');
}

function backUpFile(name, fileId, folder, now) {
  const original = DriveApp.getFileById(fileId);
  const bytes = original.getBlob().getBytes();
  const copies = listCopies(folder, name);
  const problem = findProblem(original, name, bytes, copies);

  saveCopy(folder, copyName(name, now, Boolean(problem)), bytes);

  if (problem) {
    return `${problem} The copy is marked ${SUSPECT_MARK} and no older copy was deleted.`;
  }
  trashOldCopies(copies, now);
  return null;
}

function findProblem(original, name, bytes, copies) {
  if (original.isTrashed()) {
    return 'the original is in the trash.';
  }
  if (original.getName() !== name) {
    return `the original was renamed to "${original.getName()}".`;
  }
  if (!holdsJsonData(bytes)) {
    return 'the original is empty or cannot be read.';
  }

  const lastGood = newestGoodCopy(copies);
  if (lastGood && bytes.length < lastGood.getSize() * SMALLEST_NORMAL_SIZE_RATIO) {
    return `the original shrank from ${lastGood.getSize()} to ${bytes.length} bytes.`;
  }
  return null;
}

function holdsJsonData(bytes) {
  try {
    const zipped = Utilities.newBlob(bytes, 'application/x-gzip');
    const text = Utilities.ungzip(zipped).getDataAsString('UTF-8').replace(/^\uFEFF/, '');
    return Object.keys(JSON.parse(text)).length > 0;
  } catch (error) {
    return false;
  }
}

function saveCopy(folder, name, bytes) {
  const copy = folder.createFile(Utilities.newBlob(bytes, 'application/gzip', name));
  if (copy.getSize() !== bytes.length) {
    copy.setName(name.replace(EXTENSION, `${SUSPECT_MARK}${EXTENSION}`));
    throw new Error('The saved copy is incomplete.');
  }
}

function copyName(name, now, isSuspect) {
  const timestamp = Utilities.formatDate(now, TIME_ZONE, 'yyyy-MM-dd_HHmm');
  return `${baseName(name)}_${timestamp}${isSuspect ? SUSPECT_MARK : ''}${EXTENSION}`;
}

function listCopies(folder, name) {
  const copyPattern = new RegExp(`^${baseName(name)}_\\d{4}-\\d{2}-\\d{2}_\\d{4}(${SUSPECT_MARK})*\\.json\\.gz$`);
  return toArray(folder.getFiles()).filter(file => copyPattern.test(file.getName()) && !file.isTrashed());
}

function newestGoodCopy(copies) {
  return copies
    .filter(copy => !copy.getName().includes(SUSPECT_MARK))
    .sort((a, b) => b.getDateCreated().getTime() - a.getDateCreated().getTime())[0];
}

function trashOldCopies(copies, now) {
  const oldestToKeep = now.getTime() - KEEP_DAYS * MILLISECONDS_PER_DAY;
  copies
    .filter(copy => copy.getDateCreated().getTime() < oldestToKeep)
    .forEach(copy => copy.setTrashed(true));
}

function isShared(folder) {
  return folder.getSharingAccess() !== DriveApp.Access.PRIVATE
    || folder.getEditors().length > 0
    || folder.getViewers().length > 0;
}

function sendWarning(problems, folder) {
  MailApp.sendEmail(
    Session.getEffectiveUser().getEmail(),
    'Financial backup needs attention',
    `${problems.join('\n\n')}\n\nBackup folder: ${folder.getUrl()}`);
}

function scheduleDailyBackup() {
  const handler = backUpDataFiles.name;
  ScriptApp.getProjectTriggers()
    .filter(trigger => trigger.getHandlerFunction() === handler)
    .forEach(trigger => ScriptApp.deleteTrigger(trigger));
  ScriptApp.newTrigger(handler).timeBased().inTimezone(TIME_ZONE).everyDays(1).atHour(RUN_AT_HOUR).create();
}

function findOnlyFile(name) {
  const files = toArray(DriveApp.getFilesByName(name)).filter(file => !file.isTrashed());
  if (files.length !== 1) {
    throw new Error(`Expected one file named ${name} in Drive, found ${files.length}.`);
  }
  return files[0];
}

function baseName(name) {
  return name.slice(0, -EXTENSION.length);
}

function toArray(iterator) {
  const items = [];
  while (iterator.hasNext()) {
    items.push(iterator.next());
  }
  return items;
}
