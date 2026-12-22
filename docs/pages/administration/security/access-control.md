---
title: Access control (OPA)
---

Reconmap utilizes Open Policy Agent (OPA) combined with Rego policies to enforce fine-grained Attribute-Based Access Control (ABAC).

## OPA Integration

OPA is deployed as a container (image `ghcr.io/reconmap/opa`, which bundles `policy/authz.rego`) in both the Docker Compose (`compose.yaml`) and Helm chart deployments. 
The C# API intercepts incoming requests and queries the OPA server to verify if the requesting user has permission to perform the desired action. The target OPA endpoint is dynamically configured via the `OPA_SERVER_URL` variable in the root `.env` file (which defaults to `http://opa:8181` inside the Docker network).

### Default Policies

The default policies are located in `policy/authz.rego`. By default:

- **Administrators** have unrestricted access to all resources.
- **Users** can only access projects they are explicitly assigned to as project members.

Reconmap currently runs `openpolicyagent/opa`, the standard OPA image (the API queries it over HTTP, so no Envoy or Istio variant is needed). Custom policies may use `and` and `or` after importing `future.keywords.and` and/or `future.keywords.or`; run `opa test policy/` after changing a policy.

GitHub Actions runs that same OPA version's policy tests whenever a file under `policy/` changes on a pull request to `main` or a push to `main`.

### Modifying Policies

The policy is built into the OPA image, so editing `policy/authz.rego` has no effect until you rebuild the image and recreate the container:

```bash
docker compose build opa
docker compose up -d opa
```

### Audit Logging

Any request that fails OPA authorization is logged into the `audit_log` table with the action `opa_authz_failed`. 
This allows system administrators to monitor and track unauthorized access attempts to restricted resources, meeting compliance and security auditing requirements.
