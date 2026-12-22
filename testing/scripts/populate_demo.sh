#!/bin/bash

# Get the directory where the script is located
SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" &> /dev/null && pwd )"

# Use the current Python if it has faker already. Otherwise install it in a virtual environment, because
# many systems don't let pip install packages globally (PEP 668).
PYTHON=python3
if ! "$PYTHON" -c "import faker" 2>/dev/null; then
    VENV_DIR="${XDG_CACHE_HOME:-$HOME/.cache}/reconmap-demo-venv"
    PYTHON="$VENV_DIR/bin/python"
    if ! "$PYTHON" -c "import faker" 2>/dev/null; then
        python3 -m venv "$VENV_DIR" && "$PYTHON" -m pip install -q -r "$SCRIPT_DIR/requirements.txt" || exit 1
    fi
fi

# Set default API URL
API_URL=${RECONMAP_API_URL:-"http://localhost:5510/api/system/data"}

# Set filename in a temporary location
DEMO_FILE="/tmp/reconmap_demo_data.json"

echo "Generating demo data..."
# Run python script from its absolute path
"$PYTHON" "$SCRIPT_DIR/generate_demo_data.py" "$@" > "$DEMO_FILE"

# Check if generation was successful
if [ ! -s "$DEMO_FILE" ]; then
    echo "Error: Demo data generation failed or file is empty."
    exit 1
fi

if [ -z "$RECONMAP_API_TOKEN" ]; then
    echo "Demo data generated in $DEMO_FILE"
    echo "To upload to the API, set RECONMAP_API_TOKEN and run this script again, or use curl:"
    echo "curl -X POST $API_URL -H \"Authorization: Bearer \$TOKEN\" -F \"importFile=@$DEMO_FILE;type=application/json\""
    exit 0
fi

echo "Uploading demo data to $API_URL..."
# Explicitly set the type in the form field for curl
# Use -w to get status code and capture full output
RESPONSE_FILE=$(mktemp)
HTTP_STATUS=$(curl -s -X POST "$API_URL" \
    -H "Authorization: Bearer $RECONMAP_API_TOKEN" \
    -F "importFile=@$DEMO_FILE;type=application/json" \
    -o "$RESPONSE_FILE" \
    -w "%{http_code}")

EXIT_CODE=0
echo "API Response (Status: $HTTP_STATUS):"
if [ "$HTTP_STATUS" -ge 200 ] && [ "$HTTP_STATUS" -lt 300 ]; then
    if command -v json_pp >/dev/null; then
        cat "$RESPONSE_FILE" | json_pp || cat "$RESPONSE_FILE"
    else
        cat "$RESPONSE_FILE"
    fi
else
    echo "Error occurred during upload."
    cat "$RESPONSE_FILE"
    echo ""
    EXIT_CODE=1
fi

rm "$DEMO_FILE" "$RESPONSE_FILE"
exit $EXIT_CODE
