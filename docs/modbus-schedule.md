# Weekly schedule: why the controller uses HTTP/XML

The [weekly schedule API](api.md#weekly-schedule) uses the unit's web interface for switching times.
Modbus still handles live status and commands. The following investigation documents why the schedule is read
separately; it does not establish that any model exposes a ventilation timetable over Modbus.

## Target and evidence

Testing used a **KWL EC 500W R** with software **2.27**, as in the [previous device observations](modbus.md).
This is easyControls 2.x, not the
easyControls 3.0 RTU register map. [Helios release notes](https://www.easycontrols.net/en/service/release-notes)
date 2.27 to 2020-07-06, later than the two manual references below.

The [Helios local web server manual](https://www.easycontrols.net/en/service/manual-local-web-server?showall=1)
describes three standard and two custom ventilation programs, or off. The timer operates in automatic mode.
Each weekday can contain up to ten switching intervals with a fan level; incomplete time fields are ignored.
Reading the selected week therefore means recovering the **weekday, from/to times and fan level** for up to
70 entries, including which slots are unused. Neither the present mode (`v00101`) nor fan level (`v00102`)
identifies future transitions. A preset number alone would require a separately verified timetable and
could not reconstruct either custom program.

## What the public easyControls adapters read

**Helios IP-Symcon.** [WeekProgram_Get](https://github.com/helios-ventilatoren/symcon-kwl-easycontrols/blob/0e78ebcd1da000215fccb884f607b3135e3a5abc/Helios/module.php#L4895-L4917)
reads `v00901` as an integer: [0–2 standard, 3–4 user-defined](https://github.com/helios-ventilatoren/symcon-kwl-easycontrols/blob/0e78ebcd1da000215fccb884f607b3135e3a5abc/Helios/module.php#L72-L76),
[5 off](https://github.com/helios-ventilatoren/symcon-kwl-easycontrols/blob/0e78ebcd1da000215fccb884f607b3135e3a5abc/Helios/module.php#L2646-L2684).
`WeeklyPlan` is a separate IP-Symcon event that sets fan levels, not a copy of the unit's switching times.
The [page scan](https://github.com/helios-ventilatoren/symcon-kwl-easycontrols/blob/0e78ebcd1da000215fccb884f607b3135e3a5abc/Helios/module.php#L696-L748)
[POSTs](https://github.com/helios-ventilatoren/symcon-kwl-easycontrols/blob/0e78ebcd1da000215fccb884f607b3135e3a5abc/Helios/module.php#L495-L534)
`xml=/data/werte9.xml` to [`/woche.htm`](https://github.com/helios-ventilatoren/symcon-kwl-easycontrols/blob/0e78ebcd1da000215fccb884f607b3135e3a5abc/Helios/module.php#L1558-L1559).
The [file lookup](https://github.com/helios-ventilatoren/symcon-kwl-easycontrols/blob/0e78ebcd1da000215fccb884f607b3135e3a5abc/Helios/module.php#L1261-L1386)
resolves `v00901` from discovered data, not a fixed page 9 mapping.

**ioBroker.helios** includes page 9 [at startup, not in the default polling list](https://github.com/iobroker-community-adapters/ioBroker.helios/blob/3c2bc3919ec619cb23f90cadaba320790533762e/main.js#L27-L50).
It [POSTs directly to `/data/werte9.xml` and parses `ID`/`VA` pairs](https://github.com/iobroker-community-adapters/ioBroker.helios/blob/3c2bc3919ec619cb23f90cadaba320790533762e/main.js#L76-L165)
as individual states. [Weekly profile `v00201`](https://github.com/iobroker-community-adapters/ioBroker.helios/blob/3c2bc3919ec619cb23f90cadaba320790533762e/datapoints.js#L932-L942)
is for the after-heater, not ventilation.

Neither HTTP/XML implementation decodes the unit's daily fan-level changes or establishes that the KWL 500
exposes them or `v00901` over Modbus.

## Verified on the unit: HTTP/XML, firmware 2.27

After signing in on the LAN, the unit's `woche.htm` showed the selected profile in `v00901`.
The page first loads `werte9.xml` and then requests `werte9<profile><weekday>.xml` for the daily data
(`weekday` 1 = Monday through 7 = Sunday). The day files were read with the same POST as the device UI,
using `xml=/data/werte9<profile><weekday>.xml` as the body. The Monday XML matched the visible UI
spot check, and all seven files for the tested profile returned ten slot records as `ID`/`VA` pairs:

| IDs | Meaning |
| --- | --- |
| `v00930`–`v00939` | Fan level (0–4) |
| `v00940`–`v00949` | Start time (`HH:mm`) |
| `v00950`–`v00959` | End time (`HH:mm`) |

Slot indices are reused per day; the requested file picks the day and profile. Empty-looking slots in this
sample were level 0 with identical `00:00` times; level 0 with different times also occurred and is a real
configured interval. The read was authenticated; anonymous access was not tested. No settings were saved,
no Modbus requests were sent, and the controller was not stopped.

## Negative evidence and limits

- The [Helios download catalogue](https://www.easycontrols.net/de/component/jdownloads/category/4-software?rCH=-2)
  distinguishes the easyControls gateway for units up to 600 m³/h from the larger-unit controller.
  The catalogue, help and release notes were available as indexed excerpts. The original download server timed
  out and the [82269 07/14 mirror](https://www.lueftungsmarkt.de/mediafiles/Sonstiges/KWL_EC_200_300_W/KWL-Modbus_Gateway_82269_0714_D_E_F.pdf)
  returned HTTP 403. Neither edition was independently reviewed in full.
- The [TapHome transcription of 82269 09/16](https://taphome.com/compatibility/devices/helios-easycontrols/manufacturer/easycontrols-2.0-modbus-tcp.md)
  covers pages 1–20 of 48. Its weekly entry `v00201` refers to `v00230`–`v00259` for **NHZ** (after-heating).
  `v00601`–`v00606` describe holiday operation. No ventilation timetable or `v00901` appears in that transcription.
- Neither the [Home Assistant 2.x definitions](https://github.com/laszlojakab/homeassistant-easycontrols/blob/f9c1015734bd8f412c165babd6c33668cd0b856a/custom_components/easycontrols/const.py)
  nor [eazyctrl's Modbus table](https://github.com/baradi09/eazyctrl/blob/7dda21c9c96afa3f2700ff984cff6f9ccd2b5c55/src/eazyctrl.py#L70-L85)
  supplies the missing mapping. These are client subsets, not firmware inventories. In particular,
  [bypass state `v02119`](modbus.md#bypass-read-only-in-the-controller) worked on 2.27 despite being unlisted.
- The [controller](../src/HelioBreeze.Device/HeliosUnit.cs) reads a fixed status set; the
  [state API](../src/HelioBreeze.Server/Api/ApiEndpoints.cs) returns cached state, not arbitrary device
  variables. No Modbus schedule read is available.

## Open questions and test gate

First obtain the complete 82269 table or ask Helios for the 2.27 **read** identifiers, lengths and encoding
for the active ventilation program and its daily records, including empty slots and preset vs. custom storage.
The observed XML IDs above identify the HTTP records, but do not establish that Modbus accepts them or offers
a way to select a day without changing an appliance setting. Do not infer Modbus support from XML filenames
or probe adjacent IDs.

Only with evidenced record IDs and a known reference week is a LAN test worthwhile:

1. Coordinate exclusive use with the deployment owner. Prefer the existing serialized client. If it must stop,
   first agree on the exact instance, maintenance window, restart procedure and verification of fresh polling,
   and obtain explicit approval. Never use the tunnel or a concurrent client.
2. Confirm the known unit and software (`v00000`, `v01101`). Use only the [name-only read sequence](modbus.md#reading-a-variable)
   (FC16 without `=`, then FC03). Check record lengths against the [client's 20-register limit](../src/HelioBreeze.Device/HeliosProtocol.cs)
   before testing. Reject mismatched echoes or truncated records. Stop on unexpected responses; never change profiles.
3. Compare all seven days, times, levels and unused slots with the existing schedule, preferably a distinct custom
   week. Confirm the selector remains unchanged. A valid `v00901` alone proves only selector access; a rejection
   excludes neither other identifiers nor other encodings. Verify normal polling resumes.
