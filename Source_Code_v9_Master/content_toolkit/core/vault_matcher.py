import os
import csv
import re

VAULT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "vault"))

# Keyword association dictionary for Indian fintech & documentary assets
VAULT_RULES = [
    {
        "file": "payment_error_shield.png",
        "keywords": ["पेमेंट फेल", "एरर", "समस्या", "परेशानी", "warning", "error", "headache", "2016"],
        "label": "पेमेंट एरर शील्ड"
    },
    {
        "file": "rupay_platinum_card.png",
        "keywords": ["कार्ड", "डेबिट कार्ड", "16 अंक", "cvv", "rupay", "debit", "card"],
        "label": "16 अंक रुपे प्लैटिनम कार्ड"
    },
    {
        "file": "smartphone_otp_alert.png",
        "keywords": ["otp", "ओटीपी", "sms", "मैसेज", "अलर्ट", "स्मार्टफोन"],
        "label": "OTP स्मार्टफोन अलर्ट"
    },
    {
        "file": "npci_gold_banking_seal.png",
        "keywords": ["npci", "एनपीसीआई", "बैंक", "अथॉरिटी", "सीजन", "authority", "vision"],
        "label": "NPCI गोल्ड सील"
    },
    {
        "file": "p2p_rupee_chat.png",
        "keywords": ["रुपये", "पैसे", "चैट", "send", "chat", "message"],
        "label": "P2P रुपया चैट"
    },
    {
        "file": "upi_3d_shield.png",
        "keywords": ["upi", "यूपीआई", "सुरक्षा", "शील्ड", "shield", "2016"],
        "label": "UPI 3D शील्ड (2016)"
    },
    {
        "file": "paytm_soundbox_phonepe_qr.png",
        "keywords": ["qr", "क्यूआर", "स्कैन", "paytm", "phonepe", "साउंडबॉक्स"],
        "label": "Paytm / PhonePe QR"
    },
    {
        "file": "india_cyber_map.png",
        "keywords": ["भारत", "मैप", "नेटवर्क", "map", "network", "cities"],
        "label": "भारत साइबर मैप"
    },
    {
        "file": "chai_tapri_soundbox.png",
        "keywords": ["चाय", "टपरी", "दुकान", "साउंडबॉक्स", "ध्वनि", "काउंटर"],
        "label": "चाय टपरी साउंडबॉक्स"
    },
    {
        "file": "payment_success_greentick.png",
        "keywords": ["सफल", "सक्सेस", "पेमेंट", "success", "payment", "टिक"],
        "label": "पेमेंट सक्सेस ग्रीन टिक"
    }
]

def match_line_to_vault(line_text):
    """Matches a line of text against known vault assets by keyword density."""
    clean_text = line_text.lower()
    best_match = None
    max_score = 0
    
    for rule in VAULT_RULES:
        score = 0
        for kw in rule["keywords"]:
            if kw.lower() in clean_text:
                score += len(kw)  # longer matches carry more weight
        if score > max_score:
            max_score = score
            best_match = rule
            
    if best_match and max_score > 0:
        return best_match
    return None

def scan_vault():
    """Returns all available PNG files in vault."""
    if not os.path.exists(VAULT_DIR):
        return []
    return [f for f in os.listdir(VAULT_DIR) if f.endswith(".png")]
