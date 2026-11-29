#!/usr/bin/env python3
"""Run repeatable retrieval checks against the Aspros RAG Demo Search API.

Uses only the Python standard library. This measures retrieval relevance, not
whether the retrieved content is sufficient evidence for a generated answer.
"""
from __future__ import annotations

import argparse
import json
import os
import sys
import urllib.error
import urllib.request
from pathlib import Path

DEFAULT_KB_ID = "ebc242b4-0cb1-4e4c-87e2-7a0e5a59c548"
CASES_PATH = (
    Path(__file__).resolve().parents[1]
    / "samples"
    / "Rag.KnowledgeBase.Api"
    / "evaluation"
    / "search-cases.json"
)


def post_search(base_url: str, knowledge_base_id: str, query: str, take: int) -> list[dict]:
    url = f"{base_url.rstrip('/')}/api/knowledge-bases/{knowledge_base_id}/search"
    payload = json.dumps({"query": query, "take": take}).encode("utf-8")
    request = urllib.request.Request(
        url,
        data=payload,
        headers={"Content-Type": "application/json", "Accept": "application/json"},
        method="POST",
    )
    try:
        with urllib.request.urlopen(request, timeout=60) as response:
            body = json.loads(response.read().decode("utf-8"))
    except urllib.error.HTTPError as error:
        detail = error.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"Search API returned HTTP {error.code}: {detail}") from error

    results = body.get("results", [])
    if not isinstance(results, list):
        raise RuntimeError("Search API response field 'results' is not an array.")
    return results


def document_id(item: dict) -> str:
    value = item.get("documentId", item.get("DocumentId", ""))
    return str(value).lower()


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--base-url",
        default=os.getenv("RAG_API_BASE_URL", "http://127.0.0.1:7280"),
    )
    parser.add_argument(
        "--knowledge-base-id",
        default=os.getenv("RAG_KNOWLEDGE_BASE_ID", DEFAULT_KB_ID),
    )
    parser.add_argument("--take", type=int, default=3)
    parser.add_argument(
        "--strict",
        action="store_true",
        help="Exit with status 1 when known retrieval expectations are not met.",
    )
    args = parser.parse_args()

    if not 1 <= args.take <= 20:
        parser.error("--take must be between 1 and 20")

    cases = json.loads(CASES_PATH.read_text(encoding="utf-8"))
    positive_top1 = 0
    positive_recall_at_3 = 0
    positive_total = 0
    fully_negative_false_positives = 0
    fully_negative_total = 0
    related_unanswerable_retrieved = 0
    related_unanswerable_total = 0
    failures = 0

    for case in cases:
        results = post_search(
            args.base_url, args.knowledge_base_id, case["query"], args.take
        )
        ranked_ids = [document_id(item) for item in results]
        expected = {value.lower() for value in case["expectedDocumentIds"]}
        hit_positions = [
            index + 1
            for index, value in enumerate(ranked_ids)
            if value in expected
        ]
        category = case["category"]

        if category == "direct_positive":
            positive_total += 1
            positive_top1 += bool(ranked_ids and ranked_ids[0] in expected)
            positive_recall_at_3 += bool(
                hit_positions and min(hit_positions) <= min(3, args.take)
            )
            if not hit_positions:
                failures += 1
        elif category == "fully_negative":
            fully_negative_total += 1
            false_positive = bool(results)
            fully_negative_false_positives += false_positive
            failures += false_positive
        elif category == "related_but_unanswerable":
            related_unanswerable_total += 1
            related_unanswerable_retrieved += bool(hit_positions)

        print(
            json.dumps(
                {
                    "id": case["id"],
                    "category": category,
                    "answerable": case["answerable"],
                    "expectedDocumentIds": sorted(expected),
                    "rankedDocumentIds": ranked_ids,
                    "scores": [
                        item.get("score", item.get("Score")) for item in results
                    ],
                    "relevantRank": min(hit_positions) if hit_positions else None,
                    "count": len(results),
                },
                ensure_ascii=False,
            )
        )

    print("\n=== Retrieval evaluation summary ===")
    print(f"Direct-positive Top-1: {positive_top1}/{positive_total}")
    print(f"Direct-positive Recall@{min(3, args.take)}: {positive_recall_at_3}/{positive_total}")
    print(
        "Fully-negative false positives: "
        f"{fully_negative_false_positives}/{fully_negative_total}"
    )
    print(
        "Related-but-unanswerable topic retrieved: "
        f"{related_unanswerable_retrieved}/{related_unanswerable_total}"
    )
    print(
        "Note: related-but-unanswerable retrieval is not a retrieval false positive; "
        "answerability must be evaluated by Chat separately."
    )
    print(f"Evaluation failures: {failures}")
    return 1 if args.strict and failures else 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (
        OSError,
        json.JSONDecodeError,
        RuntimeError,
        urllib.error.URLError,
    ) as error:
        print(f"Evaluation failed: {error}", file=sys.stderr)
        raise SystemExit(2)
