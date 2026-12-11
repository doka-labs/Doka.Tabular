# Database images

## Images

`compose.yml` pins every image by tag and by the digest of its
multi-platform index; no other file holds a pin.

| Service | Image | Used by |
| --- | --- | --- |
| `mariadb1011` | `mariadb:10.11.20` | MySQL tests |
| `mariadb114` | `mariadb:11.4.14` | MySQL tests |
| `mariadb118` | `mariadb:11.8.10` | MySQL tests |
| `mariadb123` | `mariadb:12.3.4` | MySQL tests, samples |
| `mysql84` | `mysql:8.4.13` | MySQL tests |
| `mysql97` | `mysql:9.7.4` | MySQL tests |
| `postgres15` | `postgres:15.20` | PostgreSQL tests |
| `postgres16` | `postgres:16.16` | PostgreSQL tests |
| `postgres17` | `postgres:17.12` | PostgreSQL tests |
| `postgres18` | `postgres:18.7` | PostgreSQL tests |
| `postgres19` | `postgres:19.0` | PostgreSQL tests |

## How tests use the images

The database tests and samples embed `compose.yml` as a resource and read the
`image:` line of their service; the MySQL tests take the service from
`DOKA_TABULAR_MYSQL_TARGET`, `mariadb123` when it is unset, and the
PostgreSQL tests from `DOKA_TABULAR_POSTGRES_TARGET`, `postgres19` when it is
unset. They do not use the Compose services below. Testcontainers starts one server per
test run from the pinned image and removes it when the run ends, so no server
outlives a run.

## Update an image

Change the tag and the digest of the service in the same commit as the test
changes the new version needs. The current index digest of a tag:

```sh
docker buildx imagetools inspect mariadb:12.3.4 --format '{{json .Manifest.Digest}}'
```

Expected: the digest of the multi-platform index in quotes, `"sha256:..."`;
without the quotes it is the value after `@` in the `image:` line.

## Run a database locally

Start a service and wait until it is healthy:

```sh
docker compose -f docker/compose.yml up -d --wait mariadb123
```

Expected: `Container doka-tabular-mariadb123-1 Healthy`. Run a sample against
it:

```sh
DOKA_TABULAR_SAMPLE_SERVER=mariadb123 dotnet run --project samples/Doka.Tabular.Samples.Journals --framework net11.0
```

The sample recreates its database at its start, named after the last part of
its namespace, here `tabular_sample_journals`, and leaves its data there until
its next run. The samples connect to the MariaDB
and MySQL services only.

## Connect from an IDE

| Service | Host and port | Database | User | Password |
| --- | --- | --- | --- | --- |
| `mariadb1011` | `127.0.0.1:34011` | `tabular` | `tabular` | `tabular-local` |
| `mariadb114` | `127.0.0.1:34014` | `tabular` | `tabular` | `tabular-local` |
| `mariadb118` | `127.0.0.1:34018` | `tabular` | `tabular` | `tabular-local` |
| `mariadb123` | `127.0.0.1:34023` | `tabular` | `tabular` | `tabular-local` |
| `mysql84` | `127.0.0.1:34084` | `tabular` | `tabular` | `tabular-local` |
| `mysql97` | `127.0.0.1:34097` | `tabular` | `tabular` | `tabular-local` |
| `postgres15` | `127.0.0.1:54415` | `tabular` | `tabular` | `tabular-local` |
| `postgres16` | `127.0.0.1:54416` | `tabular` | `tabular` | `tabular-local` |
| `postgres17` | `127.0.0.1:54417` | `tabular` | `tabular` | `tabular-local` |
| `postgres18` | `127.0.0.1:54418` | `tabular` | `tabular` | `tabular-local` |
| `postgres19` | `127.0.0.1:54419` | `tabular` | `tabular` | `tabular-local` |

The databases of the samples are read with the user `root` and the password
`tabular-local-root`. These are local defaults: `TABULAR_DEV_DATABASE`,
`TABULAR_DEV_USER`, `TABULAR_DEV_PASSWORD`, `TABULAR_DEV_ROOT_PASSWORD` and
one port variable per service, the service name in capitals, for example
`TABULAR_DEV_MARIADB123_PORT`, override them for `compose.yml` and the
samples.

## Stop and clean up

```sh
docker compose -f docker/compose.yml down
```

stops the server and keeps its data. This command deletes the data as well:

```sh
docker compose -f docker/compose.yml down --volumes
```
