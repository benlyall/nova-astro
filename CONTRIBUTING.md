# Contributing to NOVA

Thanks for wanting to help. NOVA is a spare-time project looked after by one person, so this page is about making sure
your time isn't wasted. Replies can take a while, especially around holidays and clear nights.

## Without writing any code

- **Something's not working:** [report it](https://github.com/geoffpedder/nova-astro/issues/new/choose), with the output
  of `nova doctor`.
- **It works with your equipment:** that's useful to hear too, as NOVA has only been used with a few mounts and cameras.
- **You have an idea:** open an issue saying what you're trying to do at the telescope.

## Before you write code

**Small fixes** (a bug, a typo, something unclear in the docs) can go straight to a pull request.

**For anything bigger, open an issue first** and wait for a yes. That means new features, new tabs or panels, changes to
how something works, and new dependencies. It takes a few minutes, and can save you days on something that doesn't fit
or that would be better done another way.

## What fits

- **Simple beats complete.** NOVA is used in the dark, often on a phone or tablet. Every button makes the others harder
  to find, so a small change to something that's already there is better than a new screen.
- **It has to be looked after.** Whatever is merged needs fixing and updating for years, so a good, well-made feature
  can still be turned down because of its size.
- **It works in a field.** Nothing at the telescope can depend on the internet.
- **It might belong outside NOVA.** Everything the page does goes through [an API](docs/DEVELOPING.md#api), so
  dashboards, status screens and scripts can be projects of their own.

Sometimes an idea is taken but built in a smaller or different way. If so, you'll be told why.

## Sending a pull request

[Developing NOVA](docs/DEVELOPING.md) explains how the code fits together and how to build it. You don't need a
telescope: there's a built-in simulator.

1. Keep to one change per pull request. Two features are two pull requests.
2. Run the checks (the tests take several minutes):

   ```bash
   dotnet test tests/Nova.Tests
   cd web && npm run check
   ```

3. Add tests for changes to the server.
4. Try it in the simulator. If it changes the page, look at it on a phone-sized screen and in night mode too.
5. Add a line to [CHANGELOG.md](CHANGELOG.md) under **Unreleased**, written for people who use NOVA, and update the
   [user guide](docs/USER-GUIDE.md) if how something works has changed.
6. In the description, say what equipment you tried it on. "Only the simulator" is fine, as long as it says so.

**Take extra care with anything that moves or protects equipment:** the mount, focuser, roof, cooling, meridian flips
and stopping for bad weather. Say what happens if it goes wrong halfway, such as when a driver crashes or the connection
drops.

## Licence

NOVA is under the [GNU General Public License](LICENSE), version 3 or later. By sending a pull request you agree to your
work being shared under the same licence. Only send code you wrote or are allowed to share that way, and say where it's
from if it isn't yours.
