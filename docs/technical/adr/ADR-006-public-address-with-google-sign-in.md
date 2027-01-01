# Open the App From Anywhere Behind a Google Sign-In

- Status: Accepted
- Date: 2026-12-31
- Deciders: Gleison Gibellato da Silva
- Related: `docs/completed/remote-access-plan.md` (every decision and check), `infra/production/README.md` (how it works today), `infra/production/sign-in-rules.md` (the rules), `docs/emergency.md` (what to do when something goes wrong), `docs/baseline/06-api.md` §Authentication, `docs/technical/prd/P79-prd-read-only-access/` (the roles), `ADR-004-closed-container.md`, `ADR-005-alert-emails.md`

## Status

Accepted. Live since 2026-12-31. Implemented by pull requests 1828 to 1853, among them P79 (the roles),
1842 to 1847 (the sign-in, tried with test data) and 1853 (the installed app). Replaces the part of ADR-004
that says the app has no login. The rest of ADR-004 stands.

## Context

The app could be opened only at home, and there by every device on the Wi-Fi, guests included, with no
sign-in. The user wanted three things:

- **Use the app and Grafana from the phone, away from home,** with nothing to install on the phone or on
  Windows and nothing to pay.
- **Let a second person see everything and change nothing.**
- **Close the app to everybody else,** also on the home network.

The data is a household's complete finances. A backup can undo a change made by a stranger. Nothing can
undo a stranger having read it.

## Decision

1. **The app has a public address, given by Tailscale Funnel in a container.** It needs no open port on the
   router and hides the home IP address. Stopping that container closes the address.
2. **A Google sign-in stands in front of every address of the app,** on this computer too. oauth2-proxy does
   it, in one container per address. Every request goes through it, so there is no way around it. Only the
   health check is open, on a port of its own.
3. **Only listed people get in.** Google lets any account through, so the lists decide: one in the sign-in
   and one in the app.
4. **The app knows two roles, `admin` and `viewer`,** by the signed-in email. The server refuses every save
   of a viewer; hiding the buttons is only for comfort.
5. **The app trusts only `door-in`,** which adds a secret to each request. Another container that is hacked
   can't call the app and pretend to be the admin.
6. **A switch makes the public address read-only for everyone,** off by default.
7. **The sign-in cookie stops at oauth2-proxy.** Grafana takes the email from the sign-in and can't use the
   cookie to open the app.
8. **Each secret has a folder of its own,** and each container sees only its own.
9. **The app moved from port 8080 to 8480,** open to this computer only, at `127.0.0.1`. The health check is
   on 8481.
10. **Sign-ins are watched:** a dashboard, an email for each new sign-in, and an alert when a request passes
    without a name.

## Alternatives Considered

- **A private network, such as Tailscale without Funnel.** Safer, because nothing is public.
  Rejected: it needs a program on each phone and laptop.
- **An open port on the router.** Rejected: it shows the home IP address and needs a certificate and a name.
- **A login inside the app.** Decided on 2026-12-25 and replaced: passwords, second steps and lost
  passwords would be ours to build and keep safe. Google already does them.
- **Traefik asking oauth2-proxy about each request (`ForwardAuth`).** Rejected: it relies on forwarded
  headers, the subject of several past security reports in both programs.
- **nginx in front of Grafana to remove the cookie.** Rejected: one more program, and oauth2-proxy can
  remove it itself.
- **A name that points to this computer's home address, for the second person.** Rejected: the router
  removes such answers, so each device would need a change.

## Consequences

### Positive

- The app opens from any browser, with a second step that Google asks for when the account has one.
- A guest on the Wi-Fi no longer reaches the app.
- The second person can look at everything without any risk to the data.
- A hacked Grafana, Collector or `door-out` can't open the app as the admin.

### Negative

- **oauth2-proxy is the only lock on the public address.** A serious flaw in it would show the finances to a
  stranger. Its updates can't wait, and the settings stay few on purpose.
- Scanners find the address within a minute, and knock all day.
- The safety of the data depends on two Google accounts and the phones that are signed in to them.
- Without internet nobody can sign in, not even on this computer. A sign-in already made lasts 7 days.
- The test container and the development servers have no sign-in, so the public address must be closed while
  `data/` holds a copy of the real data.
- An app version older than the roles would let a viewer save.
- Three containers more to update: the two sign-ins and Tailscale.

## Later Changes

- **2027-01-01, a second lock:** oauth2-proxy is no longer the only lock on the app. The app checks the proof
  Google signed (`infra/production/sign-in-rules.md`, rule 18). Two points above changed with it: a sign-in lasts
  7 days from its last use, and it ends within the hour when Google can't be reached.

## Review This Decision When

- A serious flaw appears in oauth2-proxy, or it stops being maintained.
- Tailscale changes Funnel, which is in beta, or starts to charge for it.
- A third person, or rights per page, are needed.
- The app moves to another computer or to Kubernetes.
