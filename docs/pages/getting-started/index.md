---
title: Getting started
---

Set up a local Reconmap instance and run your first project. To look around without installing anything, use the [live demo](live-demo.md).

## Install

You need [Git](https://git-scm.com/), [Docker](https://docs.docker.com/get-docker/) and [Docker Compose](https://docs.docker.com/compose/install/).

```shell
git clone https://github.com/reconmap/reconmap.git
cd reconmap
docker compose up -d
```

Open <http://localhost:5500> in a [supported browser](browser-requirements.md) and log in with the [default credentials](../installation/default-credentials.md).

For servers and production use, see [Deployment options](../installation/index.md).

## First steps

1. [Add your client](../user-guide/projects/organisations.md) as an organisation.
2. [Create a project](../user-guide/projects/create.md) and [add your team](../user-guide/projects/members.md).
3. [Add a runner](../administration/runners/index.md#adding-a-runner), the machine that executes the security tools. The default Docker Compose setup does not start one.
4. [Run a scan](../user-guide/scans/index.md), or [create findings](../user-guide/findings/create.md) by hand.
5. Review the [findings](../user-guide/findings/index.md) and [send the report](../user-guide/reports/index.md).

Optionally, [choose an AI model](../administration/configuration/ai-providers.md) to help plan scans and triage findings.
