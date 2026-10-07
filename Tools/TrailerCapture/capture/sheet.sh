#!/bin/bash
# sheet.sh <video> <out.jpg> [every_seconds] [cols]
E=${3:-1}; C=${4:-8}
ffmpeg -v error -y -i "$1" -vf "fps=1/$E,scale=258:-1,tile=${C}x3:padding=4" -frames:v 1 -q:v 3 "$2"
