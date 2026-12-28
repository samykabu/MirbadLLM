# Portable runtime releases

Install and Move use the same versioned JSON in `src/MirbadLLM.Agent.Contracts/Recipes`. Each release pins the image, Linux GPU platform, repository commits, file selection and byte budgets. Keep released IDs and tags immutable. Use a new ID for a new engine. Add `upgradeFrom` only for the same model, runtime, compatible launch flags and checkpoint selection.

## Publishing a private runtime

Adding `mirrorRepository` and `imageBytes` opts an existing ARM64 image into the protected publisher. On a reviewed catalog push to main, the DGX runner checks Harbor using the pull account and skips published digests. Missing releases require the approved original image on the runner. It checks the local manifest ID, streams the original archive into a disposable daemon, checks identity again, pushes to the configured repository and verifies read-only access. No model folder is mounted. Public recipes without this field continue to pull by digest from their upstream registries.

Configure the GitHub environment `mirbad-runtime-mirror` for protected main with `MIRBAD_MIRROR`, `MIRROR_INGRESS`, `HARBOR_CI_USERNAME`, `HARBOR_CI_PASSWORD`, `HARBOR_PULL_USERNAME` and `HARBOR_PULL_PASSWORD`. The runner needs Docker, Python 3 and sufficient temporary disk. Run `python3 deploy/runtime-catalog.py` to review the deduplicated releases. Use **Mirror approved runtimes** on main to retry. If an existing tag conflicts, publish a new version.

## Nodes and upgrades

Configure the master with `MIRBADLLM_RECIPE_MIRROR` (host/project/path, without scheme) and its read-only user and password. Enrollment supplies the registry authority for an unauthenticated HTTPS registry v2 check. Existing standalone agents can set `Agent:RecipeMirror`. Verify private DNS and TLS from both agent and Docker daemon. Authorization and digest checks happen on the actual pull. A cached image remains usable during a registry outage. Container filesystem space is an estimate for Docker storage. Separate data roots and shared layers can change the actual space required.

Use **Install** to choose the release and target. The optional copy checkbox is available for a compatible source. With MCP, read `mirbad_list_recipes`, call `mirbad_preview_recipe` with the new recipe ID, node ID and the listed `upgradeFrom` model ID, then pass that same ID as `settingsFrom` to `mirbad_install_recipe`. Poll `mirbad_get_recipe_install`. This creates a separate manual-start profile with the saved tuning and the new image. The original profile, placement and routing are unchanged. Keep the old profile installed. After testing the new version, use `mirbad_get_stable_name` to record the original ordered candidates and routing policy before switching with `mirbad_set_stable_name`. Restore that order and policy to roll back. Direct callers can switch back to the old served name.
