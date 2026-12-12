bc++ for Linux / macOS
======================

Needs GNU bc 1.07 or newer on PATH (it is not bundled):
  Debian/Ubuntu:  sudo apt install bc
  macOS:          brew install bc    (the bc that ships with macOS is not GNU bc)

Run:
  ./bin/sbc     scientific calculator
  ./bin/gbc     terminal graphing calculator
Type 'help' inside either program.

macOS: if Gatekeeper blocks the programs, run this in this folder:
  xattr -dr com.apple.quarantine .

Set SBC_BC=/path/to/bc to use a specific bc.
