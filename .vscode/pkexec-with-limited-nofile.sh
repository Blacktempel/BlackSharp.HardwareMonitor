#!/bin/sh

set -eu

ulimit -S -n 1024
exec "$@"
