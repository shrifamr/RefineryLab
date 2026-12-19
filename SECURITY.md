# Security policy

## Scope

RefineryLab is a local desktop learning and laboratory workflow assistant. It is not validated for regulated laboratory release, refinery process control, or safety-critical operation.

## Reporting a vulnerability

Please use GitHub's private vulnerability reporting feature if it is enabled for this repository. Otherwise, contact the maintainer privately through the profile linked from the repository. Do not include plant credentials, customer information, sample data, or other confidential material in a public issue.

## Data handling

The application stores records as JSON under the local Windows user profile and does not transmit them. Live JSON files are not encrypted; use Windows account and folder permissions to protect them. The encrypted workspace export uses AES-GCM with a passphrase-derived key (PBKDF2-HMAC-SHA256, 600,000 iterations). Keep the passphrase separately; it cannot be recovered by the application. Parameter selection follows the available [OWASP password storage guidance](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html), but the backup feature is not a substitute for an organization-managed key service or security review.

Windows account role mappings are workflow controls, not a separate authentication system. The audit hash chain can detect edits that break the recorded chain, but it is not signed and does not protect against a privileged local user who can rewrite the workspace and regenerate hashes. Workspace exports can contain confidential information; protect them according to the applicable organization policy.

