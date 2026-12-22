#!/usr/bin/env bash
# Writes the header of a GGUF model (version 3, little-endian, as llama.cpp writes it) for the demo's "runtimes" state
# (demo.sh): the metadata the agent's GGUF reader keeps and one tensor whose shape carries the model's parameters, but no
# tensor data, so the file is a few hundred bytes. The reader takes the sizes from the shapes (it never reads the data),
# so the model editor shows the header, the estimate and the file picks as for a real download.
#
#   gguf.sh <file> <general.name> <file type> <ggml type> <blocks> <context> <embedding> <heads> <kv heads> <rows>
#
# <file type> is general.file_type (15 = Q4_K_M, 7 = Q8_0); <ggml type> the tensor's type (12 = Q4_K, 8 = Q8_0); the
# tensor is <embedding> x <rows>, so the parameter count is their product. The architecture is qwen3.
set -euo pipefail

le() { # <number> <bytes>: the number, little-endian
  local i
  for (( i = 0; i < $2; i++ )); do printf "\\x$(printf %02x $(( ($1 >> (8 * i)) & 255 )))"; done
}
text() { le ${#1} 8; printf '%s' "$1"; } # a GGUF string (ASCII only: the length is in characters)
u32() { text "$1"; le 4 4; le "$2" 4; }  # a uint32 metadata value
str() { text "$1"; le 8 4; text "$2"; }  # a string metadata value

file="$1" name="$2" ftype="$3" type="$4" blocks="$5" context="$6" embedding="$7" heads="$8" kv="$9" rows="${10}"
template="{% for message in messages %}<|im_start|>{{ message.role }}
{{ message.content }}<|im_end|>
{% endfor %}{% if add_generation_prompt %}<|im_start|>assistant
{% endif %}"
{
  printf 'GGUF'; le 3 4; le 1 8; le 12 8
  str general.architecture qwen3
  str general.name "$name"
  u32 general.file_type "$ftype"
  u32 qwen3.block_count "$blocks"
  u32 qwen3.context_length "$context"
  u32 qwen3.embedding_length "$embedding"
  u32 qwen3.attention.head_count "$heads"
  u32 qwen3.attention.head_count_kv "$kv"
  u32 qwen3.attention.key_length 128
  u32 qwen3.attention.value_length 128
  u32 qwen3.vocab_size 151936
  str tokenizer.chat_template "$template"
  text weights; le 2 4; le "$embedding" 8; le "$rows" 8; le "$type" 4; le 0 8 # the tensor: 2 dimensions, its type, offset 0
} >"$file"
