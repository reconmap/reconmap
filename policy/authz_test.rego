package reconmap.authz

test_user_can_read_scoped_collections if {
	data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": []},
		"resource": {},
		"resource_type": "findings",
		"method": "GET",
	}
}

test_user_can_modify_unscoped_attachments_and_notes if {
	data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": []},
		"resource": {},
		"resource_type": "attachments",
		"method": "POST",
	}
}

test_only_users_can_access_unscoped_secrets if {
	data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": []},
		"resource": {},
		"resource_type": "secrets",
		"method": "PATCH",
	}
}

test_only_privileged_roles_can_manage_webhooks if {
	data.reconmap.authz.allow with input as {
		"user": {"role": "administrator", "member_project_ids": []},
		"resource": {},
		"resource_type": "webhooks",
		"method": "GET",
	}

	data.reconmap.authz.allow with input as {
		"user": {"role": "superuser", "member_project_ids": []},
		"resource": {},
		"resource_type": "webhooks",
		"method": "DELETE",
	}

	not data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": []},
		"resource": {},
		"resource_type": "webhooks",
		"method": "POST",
	}
}

# Project, task, finding and report ids are UUIDs, so membership compares strings.
test_project_membership_uses_uuid_ids if {
	data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": ["018f0000-0000-7000-8000-000000000001"]},
		"resource": {"project_id": "018f0000-0000-7000-8000-000000000001", "id": "4b0f1c22-6a52-4d07-9a4f-2b1f3d4e5a6b"},
		"resource_type": "findings",
		"method": "GET",
	}

	not data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": ["018f0000-0000-7000-8000-000000000001"]},
		"resource": {"project_id": "018f0000-0000-7000-8000-000000000002"},
		"resource_type": "tasks",
		"method": "GET",
	}
}

test_members_can_manage_their_project_repositories if {
	data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": ["p1"]},
		"resource": {"project_id": "p1"},
		"resource_type": "repositories",
		"method": "GET",
	}

	data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": ["p1"]},
		"resource": {"project_id": "p1"},
		"resource_type": "repositories",
		"method": "POST",
	}
}

test_non_members_cannot_access_project_repositories if {
	not data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": ["p1"]},
		"resource": {"project_id": "p2"},
		"resource_type": "repositories",
		"method": "GET",
	}

	not data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": ["p1"]},
		"resource": {},
		"resource_type": "repositories",
		"method": "GET",
	}
}

test_jobs_are_listed_by_everyone_but_changed_by_project_members_only if {
	data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": ["p1"]},
		"resource": {},
		"resource_type": "jobs",
		"method": "GET",
	}

	data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": ["p1"]},
		"resource": {"project_id": "p1"},
		"resource_type": "jobs",
		"method": "POST",
	}

	not data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": ["p1"]},
		"resource": {"project_id": "p2"},
		"resource_type": "jobs",
		"method": "POST",
	}

	# Claiming a job carries no project, so only runners (administrators) can do it.
	not data.reconmap.authz.allow with input as {
		"user": {"role": "user", "member_project_ids": ["p1"]},
		"resource": {},
		"resource_type": "jobs",
		"method": "POST",
	}
}
