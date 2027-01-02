// GENERATED FILE — do not edit by hand.
//
// Written by `node scripts/generate-gate-map.mjs` from `shared/gate-map.json`: the stops of the map of the gates, and what the
// server's RoundMachine really does between them (its test writes and compares that part).

export const GATE_MAP = {
  "stops": [
    {
      "key": "PlanReview",
      "kind": "stage",
      "row": "plan",
      "when": "always",
      "tools": [
        "review_plan",
        "resolve"
      ],
      "settings": "reviews/stages",
      "log": {
        "tab": "rounds",
        "stage": "PlanReview"
      }
    },
    {
      "key": "ArchitectureGate",
      "kind": "stage",
      "row": "plan",
      "onlyHere": true,
      "when": "sometimes",
      "tools": [
        "review_variants",
        "show_variants",
        "variant_choice"
      ],
      "settings": "reviews/gate",
      "log": {
        "tab": "gates"
      }
    },
    {
      "key": "DesignGate",
      "kind": "stage",
      "row": "plan",
      "onlyHere": true,
      "when": "sometimes",
      "tools": [
        "review_variants",
        "show_variants",
        "variant_choice"
      ],
      "settings": "reviews/gate",
      "log": {
        "tab": "gates"
      }
    },
    {
      "key": "CodeReview",
      "kind": "stage",
      "row": "code",
      "when": "always",
      "tools": [
        "review_code",
        "resolve"
      ],
      "settings": "reviews/stages",
      "log": {
        "tab": "rounds",
        "stage": "CodeReview"
      }
    },
    {
      "key": "TestsReview",
      "kind": "stage",
      "row": "code",
      "onlyHere": true,
      "when": "always",
      "tools": [
        "review_tests",
        "resolve"
      ],
      "settings": "reviews/stages",
      "log": {
        "tab": "rounds",
        "stage": "TestsReview"
      }
    },
    {
      "key": "ManualTests",
      "kind": "person",
      "when": "sometimes",
      "tools": [
        "show_manual_tests",
        "manual_test_result",
        "record_manual_skip",
        "close_manual_tests"
      ],
      "settings": "reviews/gate",
      "log": {
        "tab": "gates"
      }
    },
    {
      "key": "FeatureReview",
      "kind": "stage",
      "row": "feature",
      "onlyHere": true,
      "when": "sometimes",
      "tools": [
        "review_feature",
        "resolve"
      ],
      "settings": "reviews/stages",
      "log": {
        "tab": "rounds",
        "stage": "FeatureReview"
      }
    },
    {
      "key": "DocumentReview",
      "kind": "stage",
      "row": "document",
      "when": "aside",
      "tools": [
        "review_document",
        "resolve"
      ],
      "settings": "reviews/stages",
      "log": {
        "tab": "rounds",
        "stage": "DocumentReview"
      }
    },
    {
      "key": "cons",
      "kind": "tool",
      "when": "aside",
      "tools": [
        "cons",
        "cons_close"
      ],
      "settings": "consultants/consultant",
      "log": {
        "tab": "consultations"
      }
    },
    {
      "key": "consask",
      "kind": "tool",
      "when": "aside",
      "tools": [
        "consask"
      ],
      "settings": "consultants/qconsult",
      "log": {
        "tab": "questions"
      }
    }
  ],
  "transitions": [
    {
      "from": "ArchitectureGate",
      "to": "ArchitectureGate",
      "on": [
        "good_enough",
        "neither",
        "not_reviewed",
        "proceed"
      ]
    },
    {
      "from": "ArchitectureGate",
      "to": "CodeReview",
      "on": [
        "chosen"
      ]
    },
    {
      "from": "ArchitectureGate",
      "to": "DesignGate",
      "on": [
        "chosen"
      ]
    },
    {
      "from": "CodeReview",
      "to": "CodeReview",
      "on": [
        "revise"
      ]
    },
    {
      "from": "CodeReview",
      "to": "Done",
      "on": [
        "good_enough",
        "not_reviewed",
        "proceed"
      ]
    },
    {
      "from": "DesignGate",
      "to": "CodeReview",
      "on": [
        "chosen"
      ]
    },
    {
      "from": "DesignGate",
      "to": "DesignGate",
      "on": [
        "good_enough",
        "neither",
        "not_reviewed",
        "proceed"
      ]
    },
    {
      "from": "DocumentReview",
      "to": "DocumentReview",
      "on": [
        "revise"
      ]
    },
    {
      "from": "DocumentReview",
      "to": "Done",
      "on": [
        "good_enough",
        "not_reviewed",
        "proceed"
      ]
    },
    {
      "from": "Done",
      "to": "CodeReview",
      "on": [
        "again"
      ]
    },
    {
      "from": "Done",
      "to": "TestsReview",
      "on": [
        "tests"
      ]
    },
    {
      "from": "FeatureReview",
      "to": "Done",
      "on": [
        "good_enough",
        "not_reviewed",
        "proceed"
      ]
    },
    {
      "from": "FeatureReview",
      "to": "FeatureReview",
      "on": [
        "revise"
      ]
    },
    {
      "from": "PlanReview",
      "to": "ArchitectureGate",
      "on": [
        "good_enough",
        "not_reviewed",
        "proceed"
      ]
    },
    {
      "from": "PlanReview",
      "to": "CodeReview",
      "on": [
        "good_enough",
        "not_reviewed",
        "proceed"
      ]
    },
    {
      "from": "PlanReview",
      "to": "DesignGate",
      "on": [
        "good_enough",
        "not_reviewed",
        "proceed"
      ]
    },
    {
      "from": "PlanReview",
      "to": "PlanReview",
      "on": [
        "revise"
      ]
    },
    {
      "from": "TestsReview",
      "to": "CodeReview",
      "on": [
        "again"
      ]
    },
    {
      "from": "TestsReview",
      "to": "Done",
      "on": [
        "good_enough",
        "not_reviewed",
        "proceed"
      ]
    },
    {
      "from": "TestsReview",
      "to": "TestsReview",
      "on": [
        "revise"
      ]
    }
  ]
} as const;
