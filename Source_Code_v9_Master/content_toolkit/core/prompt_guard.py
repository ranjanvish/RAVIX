# -*- coding: utf-8 -*-
"""
Prompt Guard: Generates culturally authentic, high-converting visual prompts
for Google Flow image generation, avoiding generic/sci-fi tropes.
"""

ANTI_TROPES = [
    "futuristic skyscraper",
    "sci-fi glass building",
    "generic western bank",
    "white corporate handshake",
    "american dollar sign",
    "neon cyberpunk tower"
]

STYLE_PREFIX = (
    "A clean 3D claymorphic and tactile product illustration of "
)

STYLE_SUFFIX = (
    ", high detail, crisp studio lighting, perfectly centered, "
    "completely isolated on a flat solid uniform magenta #FF00FF background, "
    "no background elements, no floor shadow, no pedestal, zero gradients."
)

INDIAN_CONTEXT_ENHANCERS = {
    "bank": "official Indian banking authority emblem with Indian Rupee symbol (₹) and national seal, golden and navy blue badge",
    "card": "matte black RuPay platinum debit card with glowing contactless wifi symbol and golden EMV chip",
    "qr": "authentic blue Paytm soundbox speaker and purple PhonePe QR standee on a shop counter",
    "tea": "traditional Indian cutting chai in an authentic tea glass on a wooden tea stall tapri counter",
    "map": "3D topographic glowing network map of India showing interconnected transaction nodes across cities",
    "phone": "modern bezel-less smartphone displaying a clean Indian SMS OTP push notification banner",
    "success": "vibrant green 3D checkmark badge celebrating payment success with golden coins and festive confetti",
    "transfer": "two colorful 3D chat bubbles exchanging a glowing golden Indian Rupee coin"
}

def format_flow_prompt(concept_text):
    """
    Takes a raw concept and returns an optimized, keyable Flow prompt.
    """
    concept_lower = concept_text.lower()
    enhanced_subject = concept_text
    
    # Check for context enhancement
    for k, v in INDIAN_CONTEXT_ENHANCERS.items():
        if k in concept_lower:
            enhanced_subject = v
            break
            
    prompt = f"{STYLE_PREFIX}{enhanced_subject}{STYLE_SUFFIX}"
    return prompt
