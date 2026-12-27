# Where the starting master data comes from

Collected on 27 December 2026. These files are loaded once, by the `AddMasterData` migration.

| File | Source | Licence |
|---|---|---|
| `states.csv`, `districts.csv` | State and district names and LGD codes from the `india-regions` npm package 0.1.2 by TheMapsDaily (themapsdaily.com), compiled from the Local Government Directory, Census and state gazettes. District counts per state were compared with Wikipedia. GST state codes follow the published GSTIN state code list. | CC BY 4.0 |
| `cities.csv` | Towns from GeoNames (geonames.org) through the `cities.json` npm package 1.1.67. | CC BY 4.0 |
| `postal_codes.csv` | India Post's All India Pincode Directory through the `indiapins` PyPI package 1.1.0 (data of 21 February 2026). | Government Open Data Licence, India; package MIT |
| `tax_rules.csv` | Notifications 9/2025 and 10/2025-Central Tax (Rate) of 17 September 2025, 2/2026-Central Tax (Rate) of 27 October 2026, and entry 54 of 12/2017-Central Tax (Rate), read through public summaries of them. | Public law |
| `master_items.csv` | Written for HaritaGhar. Soil types follow the usual eight ICAR groups. | |

Things to know:

- The GST rates have not been checked by an accountant yet.
- The government sites themselves could not be reached while collecting this, so the packages and summaries above stand in for them.
- Names are the current official ones: Keralam (August 2026) and the respelled districts of Odisha (June 2026, for example Kataka for Cuttack). Town names in Odisha keep the older spelling.
- Four districts announced for West Bengal (Arambagh, Basirhat, Jangipur, Sundarbans) are left out until they have an LGD code. Areas India claims but India Post does not serve are left out too.
- India Post still files the PIN codes of 38 recently created districts under the district they were carved from.
- 54 PIN codes have no usable district in the source and are missing. The app should then let people choose the state and city by hand.
- Every district has at least one city. Where GeoNames lists none, the district's own name is used.
