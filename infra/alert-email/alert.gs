const TOKEN_KEY = 'token';
const SENT_KEY = 'sentToday';
const LAST_PROOF_KEY = 'lastProofSentAt';
const PROOF_ALERT_NAME = 'Alerts are working';
const DAYS_BETWEEN_PROOFS = 7;
const TIME_ZONE = 'Europe/London';
const MAX_EMAILS_PER_DAY = 20;
const MAX_NAME_LENGTH = 100;
const LOCK_WAIT_MILLISECONDS = 10 * 1000;
const MILLISECONDS_PER_DAY = 24 * 60 * 60 * 1000;

function setUp() {
  askForPermissions();
  const token = Utilities.getUuid() + Utilities.getUuid();
  PropertiesService.getScriptProperties().setProperty(TOKEN_KEY, token);
  console.log(`Copy this token to token.txt: ${token}`);
  sendEmail('Financial alerts are ready', 'This is a test email from the alert script.');
}

function askForPermissions() {
  ScriptApp.requireAllScopes(ScriptApp.AuthMode.FULL);
  console.log('All permissions are given.');
}

function doPost(request) {
  const alert = readAlert(request);
  if (alert) {
    handleOneAtATime(alert);
  }
  return ContentService.createTextOutput('ok');
}

function readAlert(request) {
  let message;
  try {
    message = JSON.parse(request.postData.contents);
  } catch (error) {
    return null;
  }

  const token = PropertiesService.getScriptProperties().getProperty(TOKEN_KEY);
  if (!token || message?.token !== token) {
    console.warn('Refused: wrong token.');
    return null;
  }
  return { name: readName(message), isResolved: message.status === 'resolved' };
}

function readName(message) {
  return String(message.name).replace(/[\u0000-\u001f\u007f\u2028\u2029]+/g, ' ').slice(0, MAX_NAME_LENGTH);
}

function handleOneAtATime(alert) {
  const lock = LockService.getScriptLock();
  lock.waitLock(LOCK_WAIT_MILLISECONDS);
  try {
    if (alert.name === PROOF_ALERT_NAME) {
      sendProofWhenDue(alert);
    } else {
      sendWithinDailyLimit(describeAlert(alert));
    }
  } finally {
    lock.releaseLock();
  }
}

function sendProofWhenDue(alert) {
  const properties = PropertiesService.getScriptProperties();
  const lastSentAt = Number(properties.getProperty(LAST_PROOF_KEY));
  if (alert.isResolved || Date.now() - lastSentAt < DAYS_BETWEEN_PROOFS * MILLISECONDS_PER_DAY) {
    return;
  }

  const wasSent = sendWithinDailyLimit({
    subject: 'Financial alerts are working',
    body: 'Nothing to do. This email comes about once a week.',
  });
  if (wasSent) {
    properties.setProperty(LAST_PROOF_KEY, String(Date.now()));
  }
}

function describeAlert(alert) {
  return alert.isResolved
    ? { subject: `Financial solved: ${alert.name}`, body: 'This alert is over.' }
    : { subject: `Financial alert: ${alert.name}`, body: 'Open Grafana to see what to do.' };
}

function sendWithinDailyLimit(email) {
  const sentToday = countSentToday();
  if (sentToday >= MAX_EMAILS_PER_DAY) {
    console.warn('Not sent: daily limit reached.');
    return false;
  }

  const lines = [email.body];
  if (sentToday + 1 === MAX_EMAILS_PER_DAY) {
    lines.push(`This is email ${MAX_EMAILS_PER_DAY} today, the daily limit. No more alerts are emailed until tomorrow.`);
  }
  sendEmail(email.subject, lines.join('\n\n'));
  saveSentToday(sentToday + 1);
  return true;
}

function sendEmail(subject, body) {
  MailApp.sendEmail(Session.getEffectiveUser().getEmail(), subject, body);
}

function countSentToday() {
  const saved = JSON.parse(PropertiesService.getScriptProperties().getProperty(SENT_KEY) || '{}');
  return saved.day === today() ? saved.count : 0;
}

function saveSentToday(count) {
  PropertiesService.getScriptProperties().setProperty(SENT_KEY, JSON.stringify({ day: today(), count }));
}

function today() {
  return Utilities.formatDate(new Date(), TIME_ZONE, 'yyyy-MM-dd');
}
