# 0001: Safe process execution boundary

Date: 2026-07-22

## Decision

Application constructs immutable executable/argument models after validating profile, region, and repository inputs. Infrastructure independently allowlists executable names and invokes them directly with `ProcessStartInfo.ArgumentList`. Output is bounded and sanitized. Dry-run returns before process creation.

Interactive AWS SSO and package-manager operations may use a visible process window. AWS CLI owns authentication and token storage.

## Consequences

Arbitrary UI commands and shell interpolation are excluded. `$@` is passed literally to Git. Adding an executable requires an explicit code and security review. Visible processes cannot provide redirected output, so only completion status is available for those operations.
