# Changelog

## [Unreleased]

## v1.0.105 - 2026-12-14

### Fixed

- Topics that are published on geodienste.ch but have no data to export yet no longer cause an error mail. They are retried on the next run.

## v1.0.102 - 2026-04-01

### Fixed

- Create an empty feature table if layer geometry type is unknown and no features are present.
- _lwb_bewirtschaftungseinheit_ and _lwb_nutzungsflaechen_ from the same canton must be processed sequentially, but in parallel to other topics.

## v1.0.92 - 2024-12-12

### Added

- Added _bur_nr_ to _Nutzungsflaechen_.

### Fixed

- Fix copying of geometries with interior rings.

## v1.0.81 - 2024-05-16

### Added

- Added functionality to process the topics _Perimeter Ln Sf_, _Rebbaukataster_, _Perimeter Terrassenreben_, _Biodiversitaetsfoerderflaechen_, _Bewirtschaftungseinheit_ and _Nutzungsflaechen_ whenever new data has been published to geodienste.ch.
