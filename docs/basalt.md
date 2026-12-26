# Serving Basalt packs

MirbadLLM runs Basalt v0.7.3 as a native Windows x64 process on Blackwell (SM 12.0) or a Linux Arm64 container on DGX Spark (GB10, SM 12.1). Each deployment serves one .basalt pack on one GPU. Use a pack published for Basalt and a context and slot count that fit its architecture and the node's available memory.

## DGX Spark

Build the image on the DGX from the MirbadLLM checkout. The Dockerfile checks the upstream Arm64 archive's SHA-256 and uses CUDA 13.0.2. The host needs NVIDIA Container Toolkit and a compatible NVIDIA driver (Linux 580.95.05 or newer).

```sh
docker build --platform linux/arm64 -f deploy/basalt.Dockerfile -t basalt:0.7.3 deploy
```

Select **Basalt** on the DGX node and enter `basalt:0.7.3` as the image. If the node uses digest-pinned images, push the image to the node's configured registry and approve its digest first. The image starts the Basalt CLI with MirbadLLM's arguments and is served through the agent's private container network.

## Windows x64

1. Download basalt-v0.7.3-windows-x64.zip from the [Basalt v0.7.3 release](https://github.com/jesdga95/basalt/releases/tag/v0.7.3). Its SHA-256 is 7da2e73c36262bec8d7d320eea5ac13eb8257989ff031332bd4975535ab11fbb.
2. Extract the complete archive to an administrator-managed version directory accessible to the agent service. Install Python 3.12 for the machine, the Visual C++ redistributable, and the CUDA 13 runtime libraries. Place the CUDA runtime and cuBLAS DLLs beside `bin\basalt.exe` so the service can load them with its private PATH. The [Basalt platform guide](https://github.com/jesdga95/basalt/blob/v0.7.3/docs/platforms.md) lists the required libraries and driver versions.
3. From the version directory, create its Python environment and agent manifest. Use a Python installation readable by the agent service.

```powershell
py -3.12 -m venv .venv
.venv\Scripts\python.exe -m pip install -r requirements.txt

$root = (Get-Location).Path
$files = Get-ChildItem -LiteralPath $root -Recurse -File -Force |
    Where-Object { $_.FullName -ne (Join-Path $root 'manifest.json') } |
    ForEach-Object {
        @{
            path = $_.FullName.Substring($root.Length + 1).Replace('\', '/')
            bytes = $_.Length
            sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        }
    }
@{ schemaVersion = 1; name = 'basalt'; version = 'v0.7.3'; cuda = '13.0'; allFiles = $true; files = @($files) } |
    ConvertTo-Json -Depth 4 | ForEach-Object { [IO.File]::WriteAllText((Join-Path $root 'manifest.json'), $_) }
```

4. Append an entry to Agent.Executables in the existing Windows agent configuration, replacing the paths with the installation directory. Restart the agent so it verifies the tree and reports Basalt to the portal.

```json
{
  "Name": "basalt",
  "Default": "v0.7.3",
  "Versions": [
    {
      "Version": "v0.7.3",
      "Cuda": "13.0",
      "Path": "C:/MirbadLLM/runtimes/basalt/v0.7.3/bin/basalt.exe",
      "Manifest": "C:/MirbadLLM/runtimes/basalt/v0.7.3/manifest.json"
    }
  ]
}
```

## Configure a model

Place the pack in a folder under the target node's models root, or download it from its Hugging Face repository. In the model editor, choose the node, **Basalt**, the pack folder and its exact filename. Set the context, concurrent requests, KV cache and memory budget for the target GPU. Set **KV cache type** to `auto` to use the pack's default. Basalt uses its own drafting defaults on packs with a drafter.

The mirbad_deploy_model MCP tool accepts runtime=basalt, modelFile, contextSize, parallelSlots and kvCacheDtype. It downloads just the named pack by default. Pass image for a container deployment. On Windows, choose one GPU using gpuIndices and omit image. mirbad_update_model can change context, slots and KV type. Both tools also take shortRead, imageInput, reasoningEffort (`--reasoning-effort`: none, low, medium, high, xhigh or max) and specDepth (`--spec`, draft depth 0 to 16; 0 or 1 turns drafting off). The last two need Basalt 0.10.0 or later: a node whose Basalt version is known to be older refuses them, and with an unknown version (an image tag without a version) the start shows whether the image takes them. Apply or restart to load updated runtime settings.

A request that turns thinking off sends `chat_template_kwargs.enable_thinking: false`, which wins over the model's reasoning effort setting. Muse Glimmer and Mistral 5 packs cannot stop thinking: Basalt gives them effort `low` instead, and MirbadLLM lists no `-nothink` name for them. They are recognised by the pack, folder or served name.

Readiness waits for the loaded pack. The portal reads Basalt's live decode and prefill gauges, and fleet totals use completed generation tokens.
