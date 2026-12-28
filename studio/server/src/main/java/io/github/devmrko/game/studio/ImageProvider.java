package io.github.devmrko.game.studio;

import io.github.devmrko.foundation.http.FoundationHttpClients;
import java.net.URI;
import java.time.Duration;
import java.util.*;
import org.springframework.core.io.ByteArrayResource;
import org.springframework.http.MediaType;
import org.springframework.util.LinkedMultiValueMap;
import org.springframework.util.MultiValueMap;
import org.springframework.web.client.RestClient;
import org.springframework.web.service.annotation.HttpExchange;
import org.springframework.web.service.annotation.PostExchange;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.stereotype.Component;

/** Actual API adapter. No seeded image or generated-looking placeholder fallback. */
@Component
public class ImageProvider {
    @HttpExchange(accept="application/json")
    interface Images {
        @PostExchange(url="/images/generations",contentType="application/json") Map<String,Object> generate(@RequestBody Map<String,Object> body);
        @PostExchange(url="/images/edits",contentType=MediaType.MULTIPART_FORM_DATA_VALUE) Map<String,Object> edit(@RequestBody MultiValueMap<String,Object> body);
    }
    private final Images api;
    final String model=System.getenv().getOrDefault("STUDIO_IMAGE_MODEL","gpt-image-2.5-flare");
    final String provider;
    private final String key=System.getenv().getOrDefault("OPENAI_API_KEY","");
    public ImageProvider(RestClient.Builder builder) {
        String base=System.getenv().getOrDefault("OPENAI_BASE_URL","https://api.openai.com/v1");
        provider="api.openai.com".equals(URI.create(base).getHost())?"OpenAI":"OpenAI 호환 이미지 API ("+URI.create(base).getHost()+")";
        api=FoundationHttpClients.create(builder.defaultHeader("Authorization","Bearer "+key),Images.class,
            URI.create(base),Duration.ofSeconds(10),Duration.ofSeconds(240));
    }
    boolean configured(){ return !key.isBlank(); }
    @SuppressWarnings("unchecked") byte[] generate(String description,String kind,byte[] parent) {
        if(!configured()) throw new IllegalStateException("PROVIDER_NOT_CONFIGURED");
        String instructions=kind.equals("character2d")
            ? "Game asset: exactly one full-body 2D character, entire head and feet visible, isolated on a real transparent background, no text or extra copies. This is a static character image, not an animation sheet. "
            : "Game scene background, landscape composition, readable foreground, leave space for a character and a dialogue panel, no text or UI. ";
        String prompt=(parent==null ? instructions : "Edit the supplied image. Preserve identity, composition and all unspecified details. ")+description;
        Map<String,Object> result;
        if(parent==null) {
            result=api.generate(Map.of("model",model,"prompt",prompt,"n",1,"size",kind.equals("character2d")?"1024x1536":"1536x1024",
                "background",kind.equals("character2d")?"transparent":"opaque","output_format","png","quality","medium"));
        } else {
            var form=new LinkedMultiValueMap<String,Object>();
            form.add("model",model);form.add("prompt",prompt);form.add("n","1");form.add("output_format","png");
            form.add("background",kind.equals("character2d")?"transparent":"opaque");
            form.add("image",new ByteArrayResource(parent){@Override public String getFilename(){return "reference.png";}});
            result=api.edit(form);
        }
        var entries=(List<Map<String,Object>>)result.get("data");
        if(entries==null||entries.isEmpty()||!(entries.getFirst().get("b64_json") instanceof String encoded)||encoded.length()>32_000_000)
            throw new IllegalStateException("INVALID_PROVIDER_IMAGE");
        return Base64.getDecoder().decode(encoded);
    }
}
